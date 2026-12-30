using Microsoft.UI.Xaml;
using Nox.Contracts;
using Nox.Contracts.Sdk;
using Nox.SDK;

namespace Nox.Apps.Notes;

public partial class App : Application
{
    private NotesWindow? _window;
    public static NoxSdkClient SdkClient { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var manifest = new NoxAppManifest(
            AppId: "nox-notes",
            Name: "Nox Notes",
            Version: "1.0.0",
            SdkContractVersion: NoxConstants.ContractVersion,
            RequestedPermissions: (PermissionLevel[])[PermissionLevel.Level0ReadInfo, PermissionLevel.Level1SafeLocal],
            SupportsStandalone: true,
            EntryPoint: "Nox.Notes.exe");

        SdkClient = new NoxSdkClient(manifest);
        _window = new NotesWindow(SdkClient);
        _window.Activate();

        string[] cmdArgs = Environment.GetCommandLineArgs();
        string? smokeArg = cmdArgs.FirstOrDefault(a => a.StartsWith("--smoke-exit-ms=", StringComparison.OrdinalIgnoreCase));
        if (smokeArg is not null && int.TryParse(smokeArg.Split('=')[1], out int delayMs))
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(Math.Clamp(delayMs, 500, 10000)).ConfigureAwait(false);
                _window.DispatcherQueue.TryEnqueue(() =>
                {
                    SdkClient.Dispose();
                    _window.Close();
                    Exit();
                });
            });
        }
    }
}
