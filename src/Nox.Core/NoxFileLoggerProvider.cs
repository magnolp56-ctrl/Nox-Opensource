using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nox.Security;

namespace Nox.Core;

/// <summary>
/// Strukturierter JSONL-Dateilogger mit automatischer Secret-Redaction und einfacher Rotation.
/// </summary>
public sealed class NoxFileLoggerProvider : ILoggerProvider
{
    private readonly string _logFilePath;
    private readonly object _sync = new();
    private const long MaxBytes = 2 * 1024 * 1024;

    public NoxFileLoggerProvider(string logsDirectory)
    {
        Directory.CreateDirectory(logsDirectory);
        _logFilePath = Path.Combine(logsDirectory, $"nox-{DateTime.UtcNow:yyyyMMdd}.jsonl");
    }

    public string CurrentLogPath => _logFilePath;

    public ILogger CreateLogger(string categoryName) => new NoxFileLogger(categoryName, WriteLine);

    public void Dispose()
    {
    }

    private void WriteLine(string jsonLine)
    {
        lock (_sync)
        {
            try
            {
                if (File.Exists(_logFilePath) && new FileInfo(_logFilePath).Length > MaxBytes)
                {
                    string rotated = _logFilePath + ".bak";
                    File.Move(_logFilePath, rotated, overwrite: true);
                }

                File.AppendAllText(_logFilePath, jsonLine + Environment.NewLine);
            }
            catch
            {
                // Logging darf die Anwendung niemals zum Absturz bringen.
            }
        }
    }

    private sealed class NoxFileLogger(string category, Action<string> write) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            string message = SecretRedactor.Redact(formatter(state, exception));
            string? error = exception is null ? null : SecretRedactor.Redact($"{exception.GetType().Name}: {exception.Message}");
            string payload = JsonSerializer.Serialize(new
            {
                ts = DateTimeOffset.UtcNow,
                level = logLevel.ToString(),
                category,
                message,
                error
            });
            write(payload);
        }
    }
}
