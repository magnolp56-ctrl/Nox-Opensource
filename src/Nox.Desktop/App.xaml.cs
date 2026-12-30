using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Nox.Contracts;
using Nox.Desktop.Services;

namespace Nox.Desktop;

public partial class App : Application
{
    private Mutex? _singleInstanceMutex;
    private MainWindow? _window;
    public static NoxAppHost? HostServices { get; private set; }

    public App()
    {
        try
        {
            InitializeComponent();
        }
        catch (Exception ex)
        {
            WriteStartupCrash(ex);
            throw;
        }
        UnhandledException += OnUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            _singleInstanceMutex = new Mutex(true, NoxConstants.SingleInstanceMutexName, out bool isFirstInstance);
            if (!isFirstInstance)
            {
                Exit();
                return;
            }

            HostServices = new NoxAppHost();
            HostServices.InitializeSync();

            _window = new MainWindow(HostServices);
            _window.Activate();

            // Optionales Smoke-Test-Flag für automatisierte Verifikation (--smoke-exit-ms=2500)
            string[] cmdArgs = Environment.GetCommandLineArgs();
            string? smokeArg = cmdArgs.FirstOrDefault(a => a.StartsWith("--smoke-exit-ms=", StringComparison.OrdinalIgnoreCase));
            if (smokeArg is not null && int.TryParse(smokeArg.Split('=')[1], out int delayMs))
            {
                int clamped = Math.Clamp(delayMs, 500, 15000);
                _ = Task.Run(async () =>
                {
                    await Task.Delay(clamped).ConfigureAwait(false);
                    HostServices.Logger.LogInformation("Smoke-Test abgeschlossen, beende Nox sauber.");
                    _window.DispatcherQueue.TryEnqueue(() => _window.SafeExitNox());
                });
            }
        }
        catch (Exception ex)
        {
            WriteStartupCrash(ex);
            Exit();
        }
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        try
        {
            HostServices?.Logger.LogError(e.Exception, "Unbehandelte UI-Ausnahme abgefangen: {Message}", e.Message);
            WriteStartupCrash(e.Exception ?? new InvalidOperationException(e.Message));
        }
        catch { }

        e.Handled = true;
    }

    private static void WriteStartupCrash(Exception ex)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nox", "logs");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "startup-crash.log"), $"[{DateTimeOffset.UtcNow:O}] {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { }
    }

    public void ReleaseMutex()
    {
        try
        {
            _singleInstanceMutex?.ReleaseMutex();
        }
        catch { }
        _singleInstanceMutex?.Dispose();
        _singleInstanceMutex = null;
    }
}
