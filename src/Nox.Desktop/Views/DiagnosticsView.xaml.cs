using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nox.Contracts;
using Nox.Desktop.Services;
using Nox.Platform.Windows;

namespace Nox.Desktop.Views;

public sealed partial class DiagnosticsView : UserControl
{
    private readonly NoxAppHost _host;

    public DiagnosticsView(NoxAppHost host)
    {
        _host = host;
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public void Refresh()
    {
        string crashLog = Path.Combine(_host.Paths.LogsDirectory, "startup-crash.log");
        bool hasCrash = File.Exists(crashLog) && new FileInfo(crashLog).Length > 0;

        StatusSummaryText.Text = $"Nox {NoxConstants.DisplayVersion} · Vertrag {NoxConstants.ContractVersion} · Module: {_host.ModuleRegistry.GetModules().Count} · Crash-Log: {(hasCrash ? "Vorhanden" : "Sauber")}";

        ChecksText.Text =
            $"• Autostart: {(_host.AutostartService.IsEnabled() ? "Aktiv" : "Deaktiviert (Standard)")}\n" +
            $"• Hotkeys registriert: Notfall-X={_host.ShellHost.EmergencyHotkeyRegistered}, Notfall-F12={_host.ShellHost.EmergencyAltHotkeyRegistered}, Suche={_host.ShellHost.SearchHotkeyRegistered}, Run={_host.ShellHost.RunHotkeyRegistered}, Explorer={_host.ShellHost.ExplorerHotkeyRegistered}, Settings={_host.ShellHost.SettingsHotkeyRegistered}, Terminal={_host.ShellHost.TerminalHotkeyRegistered}, Monitor={_host.ShellHost.MonitorHotkeyRegistered}\n" +
            $"• Log-Ordner: {_host.Paths.LogsDirectory}\n" +
            $"• Datenbank: {_host.Paths.DatabaseFilePath}";

        string? latestLog = Directory.Exists(_host.Paths.LogsDirectory)
            ? Directory.GetFiles(_host.Paths.LogsDirectory, "*.jsonl").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            : null;
        if (latestLog is not null)
        {
            string[] lines = File.ReadAllLines(latestLog);
            LogBox.Text = string.Join(Environment.NewLine, lines.TakeLast(40));
        }
        else
        {
            LogBox.Text = "Keine Protokolldatei gefunden.";
        }
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e) => Refresh();

    private async void OnRunNetDiagClick(object sender, RoutedEventArgs e)
    {
        _host.ShowToast("Netzwerkdiagnose läuft …");
        string result = await WindowsNetworkDiagnostics.RunQuickDiagnosticAsync();
        ChecksText.Text = result + "\n\n" + ChecksText.Text;
    }

    private void OnLaunchRecoveryClick(object sender, RoutedEventArgs e)
    {
        if (!NoxAppHost.TryStartRecoveryTool(out string err)) _host.ShowToast(err);
    }
}
