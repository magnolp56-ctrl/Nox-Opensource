using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Contracts.Agents;
using Nox.Contracts.Platform;
using Nox.Core;
using Nox.Desktop.Services;
using Nox.Intelligence;
using Nox.Platform.Windows;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class EvolutionView : UserControl, IDisposable
{
    private readonly NoxAppHost _host;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue _dispatcher;
    private readonly string? _sourceRoot = NoxPaths.FindSourceRoot();
    private bool _subscribed;

    public EvolutionView(NoxAppHost host)
    {
        InitializeComponent();
        _host = host;
        _dispatcher = DispatcherQueue;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        RefreshAll();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed) return;
        _subscribed = true;
        _host.EmergencyStopChanged += OnEmergencyStopChanged;
        RenderControlPlane();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed) return;
        _subscribed = false;
        _host.EmergencyStopChanged -= OnEmergencyStopChanged;
    }

    private void OnEmergencyStopChanged() => _dispatcher.TryEnqueue(RenderControlPlane);

    public void Dispose()
    {
        if (_subscribed)
        {
            _subscribed = false;
            _host.EmergencyStopChanged -= OnEmergencyStopChanged;
        }
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
    }

    public void SelectTab(string tab)
    {
        if (tab == "mcp") RenderMcpStudio();
        if (tab == "plugins") RenderPlugins();
        McpPane.Visibility = tab == "mcp" ? Visibility.Visible : Visibility.Collapsed;
        PluginsPane.Visibility = tab == "plugins" ? Visibility.Visible : Visibility.Collapsed;
        EvoPane.Visibility = tab == "evo" ? Visibility.Visible : Visibility.Collapsed;
        GatesPane.Visibility = tab == "gates" ? Visibility.Visible : Visibility.Collapsed;
        UpdatesPane.Visibility = tab == "updates" ? Visibility.Visible : Visibility.Collapsed;
        ControlPane.Visibility = tab == "control" ? Visibility.Visible : Visibility.Collapsed;

        TabMcpBtn.Style = (Style)Application.Current.Resources[tab == "mcp" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabPluginsBtn.Style = (Style)Application.Current.Resources[tab == "plugins" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabEvoBtn.Style = (Style)Application.Current.Resources[tab == "evo" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabGatesBtn.Style = (Style)Application.Current.Resources[tab == "gates" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabUpdatesBtn.Style = (Style)Application.Current.Resources[tab == "updates" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabControlBtn.Style = (Style)Application.Current.Resources[tab == "control" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string t }) SelectTab(t);
    }

    private void RefreshAll()
    {
        RenderMcpStudio();
        RenderPlugins();
        RenderEvolution([]);
        AnalyzeButton.IsEnabled = _sourceRoot is not null;
        EvoProposalsPanel.Children.Add(MakeMuted(_sourceRoot is null
            ? "Für die Selbstanalyse muss Nox aus dem Quellprojekt gestartet werden."
            : $"Die Selbstanalyse liest auf Anforderung den Quellcode in {_sourceRoot}."));
        RenderGates();
        RenderUpdatesAndRecovery();
        RenderControlPlane();
    }

    private void RenderMcpStudio()
    {
        string? exe = NoxAppHost.FindMcpServerExe();
        McpServerPathText.Text = exe is not null
            ? $"Nox.McpServer.exe bereit (StdIO JSON-RPC 2.0, Spez. {NoxConstants.McpProtocolVersion}, kein Netzwerk-Listener): {exe}"
            : "Nox.McpServer.exe nicht gefunden — bitte Solution kompilieren.";

        McpCatalogPanel.Children.Clear();
        McpCatalogPanel.Children.Add(MakeHeader($"Nativer Read-Only Tool-Katalog ({_host.McpRouter.GetAllTools().Count} Werkzeuge, Default Deny aktiv)"));
        foreach (var t in _host.McpRouter.GetAllTools())
        {
            McpCatalogPanel.Children.Add(MakeCard($"{t.ToolId} v{t.Version}  [{t.Flags}]", $"{t.Description}\nRecht: {t.RequiredPermission} · Timeout: {t.TimeoutSeconds}s"));
        }

        McpCatalogPanel.Children.Add(MakeHeader("MCP Inspector (automatisch redigiert)"));
        var events = _host.McpInspector.GetRecent(15);
        if (events.Count == 0)
            McpCatalogPanel.Children.Add(MakeMuted("Noch keine MCP-Ereignisse aufgezeichnet."));
        else
            foreach (var ev in events)
                McpCatalogPanel.Children.Add(MakeCard($"{(ev.Allowed ? "✓" : "✕")} {ev.MethodOrTool} [{ev.CorrelationId}]", $"{ev.ServerOrClientId} · {ev.DurationMs} ms · {ev.RedactedSummary}"));
    }

    private async void OnTestNativeMcpServerClick(object sender, RoutedEventArgs e)
    {
        if (_host.ControlPlane.EmergencyStopActive) return;
        string? exe = NoxAppHost.FindMcpServerExe();
        if (exe is null) { _host.ShowToast("Nox.McpServer.exe fehlt."); return; }

        var cfg = new NoxMcpServerConfig("nox-native-test", "Nox.McpServer", "stdio", exe, "", true, true, PermissionLevel.Level0ReadInfo, 15);
        using var client = new McpStdioClient(cfg, _host.PermissionBroker);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        TestServerButton.IsEnabled = false;
        var (ok, msg) = await client.ConnectAndDiscoverAsync(_host.AgentSupervisor.GlobalStopToken);
        TestServerButton.IsEnabled = !_host.ControlPlane.EmergencyStopActive;
        sw.Stop();
        _host.McpInspector.Record(Guid.NewGuid().ToString("N")[..8], "local-stdio", "Nox.McpServer", "initialize+tools/list", ok, sw.ElapsedMilliseconds, msg);
        RenderMcpStudio();
        _host.ShowToast(msg);
    }

    private void OnRefreshInspectorClick(object sender, RoutedEventArgs e) => RenderMcpStudio();

    private void OnManageServersClick(object sender, RoutedEventArgs e) =>
        _host.RequestRoute(NoxAppRouter.RouteInput("agents mcp"));

    private void RenderPlugins()
    {
        PluginsPanel.Children.Clear();
        PluginsPanel.Children.Add(MakeHeader("Plugin Engine — Sicherheits- & Isolationsmodell"));
        PluginsPanel.Children.Add(MakeCard("Nicht-First-Party Erweiterungen", "Unbekannter ausführbarer Plugin-Code wird niemals im Nox-Hauptprozess geladen. Nur manifestvalidierte Skills, Workflow-Vorlagen und ausdrücklich autorisierte StdIO-MCP-Server werden eingebunden."));
        var skills = _host.SkillEngine.GetSkills();
        PluginsPanel.Children.Add(MakeHeader($"Lokale Skills · {skills.Count(s => s.IsEnabled)} von {skills.Count} aktiv"));
        foreach (var skill in skills)
        {
            var report = NoxSkillEngine.ValidateSkillSafety(skill);
            var card = MakeCard($"{skill.Name} · {skill.Version}", report.Findings.Count > 0
                ? string.Join("\n", report.Findings) : skill.Description);
            var toggle = new ToggleSwitch
            {
                IsOn = skill.IsEnabled, IsEnabled = report.IsSafeToEnable && !report.RequiresManualCodeApproval,
                OnContent = "Aktiv", OffContent = "Aus"
            };
            toggle.Toggled += (_, _) =>
            {
                _host.SkillEngine.SetEnabled(skill.SkillId, toggle.IsOn);
                RenderPlugins();
            };
            ((StackPanel)card.Child).Children.Add(toggle);
            PluginsPanel.Children.Add(card);
        }
    }

    private void RenderEvolution(IReadOnlyList<NoxDetailedProposal> proposals)
    {
        AutonomyText.Text = $"Autonomiestufe: {_host.ControlPlane.AutonomyLevel} (Vorschlagsmodus — keine Selbstmodifikation!)";
        EvoProposalsPanel.Children.Clear();
        EvoProposalsPanel.Children.Add(MakeCard("Geschützte Sicherheitsgrenzen (unveränderlich ohne gesonderte Prüfung)", string.Join(" · ", ProtectedSecurityBoundaries.ProtectedIdentifiers)));
        foreach (var p in proposals)
        {
            EvoProposalsPanel.Children.Add(MakeCard(
                $"[{p.Priority}] {p.Title}{(p.TouchesProtectedSecurityBoundary ? "  (SICHERHEITSGRENZE!)" : "")}",
                $"{p.ProblemDescription}\nBetroffen: {string.Join(", ", p.AffectedComponents)} · Status: {p.Status}\nBeleg: {p.Evidence}\nVorschlag: {p.ProposedSolution}\nRisiko: {p.Risks}\nTest: {p.TestStrategy} · Rollback: {p.RollbackStrategy}",
                highlight: p.TouchesProtectedSecurityBoundary));
        }
    }

    private async void OnRunSelfAnalysisClick(object sender, RoutedEventArgs e)
    {
        if (_sourceRoot is null || _host.ControlPlane.EmergencyStopActive) return;
        var token = _host.AgentSupervisor.GlobalStopToken;
        AnalyzeButton.IsEnabled = false;
        try
        {
            var list = await Task.Run(() => NoxSelfAnalysisEngine.AnalyzeDetailed(_sourceRoot, token), token);
            token.ThrowIfCancellationRequested();
            RenderEvolution(list);
            _host.ShowToast($"Selbstanalyse abgeschlossen. {list.Count} Vorschläge.");
        }
        catch (OperationCanceledException)
        {
            _host.ShowToast("Selbstanalyse abgebrochen.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _host.ShowToast("Der Quellcode konnte nicht vollständig gelesen werden.");
        }
        finally
        {
            AnalyzeButton.IsEnabled = !_host.ControlPlane.EmergencyStopActive;
        }
    }

    private void RenderGates()
    {
        GatesPanel.Children.Clear();
        GatesPanel.Children.Add(MakeHeader($"Prüfplan für Nox {NoxConstants.DisplayVersion}"));
        GatesPanel.Children.Add(MakeCard("Architektur und Build", "Projektabhängigkeiten in ARCHITECTURE.md prüfen. Build mit dotnet build Nox.sln -c Release -p:Platform=x64 wiederholen."));
        GatesPanel.Children.Add(MakeCard("Funktion und Stabilität", "TEST_REPORT.md enthält die letzten Testergebnisse. Für einen neuen Lauf dotnet test Nox.sln -c Release -p:Platform=x64 ausführen."));
        GatesPanel.Children.Add(MakeCard("Sicherheit", $"Autostart ist {(_host.AutostartService.IsEnabled() ? "aktiv" : "aus")}. Berechtigungsregeln und offene Prüfungen stehen in SECURITY.md."));
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        GatesPanel.Children.Add(MakeCard("Speicher beim Öffnen", $"Arbeitssatz {process.WorkingSet64 / 1048576d:F1} MiB · Privater Speicher {process.PrivateMemorySize64 / 1048576d:F1} MiB"));
        GatesPanel.Children.Add(MakeCard("Veröffentlichung", "Die Prüfung der Authenticode-Signatur steht noch aus."));
    }

    private void RenderUpdatesAndRecovery()
    {
        UpdatesPanel.Children.Clear();
        UpdatesPanel.Children.Add(MakeHeader($"Nox Update Engine (Kanal: {_host.ControlPlane.ReleaseChannel})"));
        UpdatesPanel.Children.Add(MakeCard($"Nox {NoxConstants.DisplayVersion}", $"Vertrag: {NoxConstants.ContractVersion} · MCP: {NoxConstants.McpProtocolVersion}\nWindows Update bleibt vollständig unter Windows-Kontrolle. Keine automatische Installation ungeprüfter Artefakte."));
        UpdatesPanel.Children.Add(MakeCard("Supply-Chain-Transparenz", "SHA-256-Prüfsummen werden validiert; ohne echtes Authenticode-Zertifikat wird dies ausdrücklich als Release-Einschränkung ausgewiesen."));
        var recBtn = new Button { Content = "Unabhängiges Nox.Recovery.exe starten", Style = (Style)Application.Current.Resources["NoxPrimaryButtonStyle"], HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(14, 6, 14, 6) };
        recBtn.Click += (_, _) => { if (!NoxAppHost.TryStartRecoveryTool(out string err)) _host.ShowToast(err); };
        UpdatesPanel.Children.Add(recBtn);
    }

    private void RenderControlPlane()
    {
        ControlPanel.Children.Clear();
        bool stopped = _host.ControlPlane.EmergencyStopActive;
        AnalyzeButton.IsEnabled = !stopped && _sourceRoot is not null;
        TestServerButton.IsEnabled = !stopped;
        ControlPanel.Children.Add(MakeCard(
            stopped ? "STATUS: EMERGENCY STOP AKTIV" : "STATUS: Normalbetrieb",
            $"Agenten-Supervisor: {(_host.AgentSupervisor.IsGloballyStopped ? "GESTOPPT" : "Bereit")} · MCP Gateway: {(_host.McpGateway.EmergencyStopActive ? "GESTOPPT" : "Aktiv (Default Deny)")}\nDer Notfall-Stopp beendet auch Nox Connect und verwirft offene Einladungen.",
            highlight: stopped));
        if (stopped)
        {
            var reset = new Button { Content = "Emergency Stop zurücksetzen", Style = (Style)Application.Current.Resources["NoxPrimaryButtonStyle"], HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(14, 6, 14, 6) };
            reset.Click += (_, _) => { _host.SetEmergencyStop(false); _host.ShowToast("Control Plane wieder freigegeben."); };
            ControlPanel.Children.Add(reset);
        }
    }

    private void OnEmergencyStopClick(object sender, RoutedEventArgs e)
    {
        _host.SetEmergencyStop(true);
        SelectTab("control");
        _host.ShowToast("Globaler Emergency Stop (Agenten + MCP + Evolution) aktiviert!");
    }

    private static TextBlock MakeHeader(string text) => new()
    {
        Text = text, FontSize = 13.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"],
        Margin = new Thickness(0, 4, 0, 2)
    };

    private static Border MakeCard(string title, string body, bool highlight = false)
    {
        var b = new Border
        {
            Background = new SolidColorBrush(highlight ? Color.FromArgb(72, 139, 117, 255) : Color.FromArgb(145, 22, 25, 33)),
            BorderBrush = highlight ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"] : (Brush)Application.Current.Resources["NoxRimBorderBrush"],
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 9, 12, 9)
        };
        var sp = new StackPanel { Spacing = 2 };
        sp.Children.Add(new TextBlock { Text = title, FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"], TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = body, FontSize = 11.5, Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"], TextWrapping = TextWrapping.Wrap });
        b.Child = sp;
        return b;
    }

    private static TextBlock MakeMuted(string text) => new() { Text = text, FontSize = 12, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] };
}
