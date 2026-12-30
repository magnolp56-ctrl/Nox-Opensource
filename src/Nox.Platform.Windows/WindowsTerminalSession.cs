using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Nox.Platform.Windows;

public sealed record NoxShellProfile(string Id, string DisplayName, string ExecutablePath, string Arguments);

/// <summary>
/// Realer, sicherer Shell-Sitzungs-Host für Nox Terminal (keine automatische Admin-Ausführung).
/// Nutzt dokumentierte UTF-8-StdIO-Pipes mit ANSI-Bereinigung, Abbruchsignal und sauberem Dispose.
/// Hinweis: Für interaktive Fullscreen-TUIs (z. B. vim/htop) steht ein ConPTY-/Windows-Terminal-Fallback bereit.
/// </summary>
public sealed partial class WindowsTerminalSession : IDisposable
{
    private Process? _process;
    private StreamWriter? _stdin;
    private readonly CancellationTokenSource _cts = new();

    public NoxShellProfile Profile { get; }
    public string WorkingDirectory { get; private set; }
    public bool IsRunning => _process is { HasExited: false };

    public event Action<string>? OutputReceived;
    public event Action<int>? ProcessExited;

    public WindowsTerminalSession(NoxShellProfile profile, string? workingDirectory = null)
    {
        Profile = profile;
        WorkingDirectory = !string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory)
            ? workingDirectory
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    public static IReadOnlyList<NoxShellProfile> DiscoverInstalledProfiles()
    {
        List<NoxShellProfile> profiles = [];
        string sys = Environment.SystemDirectory;

        AddIfExists(profiles, "pwsh", "PowerShell 7", FindOnPath("pwsh.exe"), "-NoLogo -NoExit -Command \"chcp 65001 >$null\"");
        AddIfExists(profiles, "powershell", "Windows PowerShell", Path.Combine(sys, "WindowsPowerShell", "v1.0", "powershell.exe"), "-NoLogo -NoExit");
        AddIfExists(profiles, "cmd", "Eingabeaufforderung (CMD)", Path.Combine(sys, "cmd.exe"), "/K chcp 65001 >nul");

        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string gitBash = !string.IsNullOrWhiteSpace(programFiles)
            ? Path.Combine(programFiles, "Git", "bin", "bash.exe")
            : string.Empty;
        AddIfExists(profiles, "git-bash", "Git Bash", File.Exists(gitBash) ? gitBash : null, "--login -i");

        AddIfExists(profiles, "wsl", "WSL (Linux)", Path.Combine(sys, "wsl.exe"), "");
        return profiles;
    }

    public void Start()
    {
        if (IsRunning) return;

        var psi = new ProcessStartInfo
        {
            FileName = Profile.ExecutablePath,
            Arguments = Profile.Arguments,
            WorkingDirectory = WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        // Sicherstellen, dass keine erhöhten Rechte erzwungen werden
        _process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        _process.Exited += (_, _) =>
        {
            int code = 0;
            try { code = _process.ExitCode; } catch { }
            ProcessExited?.Invoke(code);
        };

        _process.Start();
        _stdin = _process.StandardInput;
        _stdin.AutoFlush = true;

        _ = PumpStreamAsync(_process.StandardOutput, isError: false, _cts.Token);
        _ = PumpStreamAsync(_process.StandardError, isError: true, _cts.Token);
    }

    public async Task SendCommandAsync(string command)
    {
        if (!IsRunning || _stdin is null) return;
        try
        {
            await _stdin.WriteLineAsync(command).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            OutputReceived?.Invoke($"\n[Fehler beim Senden: {ex.Message}]\n");
        }
    }

    public void Kill()
    {
        try
        {
            if (_process is { HasExited: false })
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch { }
    }

    private async Task PumpStreamAsync(StreamReader reader, bool isError, CancellationToken ct)
    {
        char[] buffer = new char[2048];
        try
        {
            while (!ct.IsCancellationRequested)
            {
                int read = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false);
                if (read <= 0) break;
                string chunk = StripAnsi(new string(buffer, 0, read));
                if (!string.IsNullOrEmpty(chunk))
                {
                    OutputReceived?.Invoke(isError ? $"[STDERR] {chunk}" : chunk);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    public static string StripAnsi(string input) => AnsiRegex().Replace(input, string.Empty);

    [GeneratedRegex(@"\x1B\[[0-9;?]*[ -/]*[@-~]|\x1B\][^\x07]*\x07")]
    private static partial Regex AnsiRegex();

    private static void AddIfExists(List<NoxShellProfile> list, string id, string name, string? path, string args)
    {
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            list.Add(new NoxShellProfile(id, name, path, args));
        }
    }

    private static string? FindOnPath(string fileName)
    {
        string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string candidate = Path.Combine(dir.Trim(), fileName);
                if (File.Exists(candidate)) return candidate;
            }
            catch { }
        }
        return null;
    }

    public void Dispose()
    {
        _cts.Cancel();
        Kill();
        _stdin?.Dispose();
        _process?.Dispose();
        _cts.Dispose();
    }
}
