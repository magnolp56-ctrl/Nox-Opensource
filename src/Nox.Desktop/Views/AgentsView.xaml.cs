using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Contracts.Agents;
using Nox.Desktop.Services;
using Nox.Intelligence;
using Nox.Platform.Windows;
using Nox.Security;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class AgentsView : UserControl, IDisposable
{
    private readonly NoxAppHost _host;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue _dispatcher;
    private NoxAgentTaskState? _currentPlan;
    private bool _subscribed;

    public AgentsView(NoxAppHost host)
    {
        InitializeComponent();
        _host = host;
        _dispatcher = DispatcherQueue;
        CodingRepoBox.Text = Nox.Core.NoxPaths.FindSourceRoot() ?? "";
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        _ = RefreshAsync();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed) return;
        _subscribed = true;
        _host.EmergencyStopChanged += OnEmergencyStopChanged;
        UpdateSupervisorText();
        RenderMcpServers();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed) return;
        _subscribed = false;
        _host.EmergencyStopChanged -= OnEmergencyStopChanged;
    }

    private void OnEmergencyStopChanged() =>
        _dispatcher.TryEnqueue(() =>
        {
            UpdateSupervisorText();
            RenderMcpServers();
        });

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
        if (tab == "mcp") RenderMcpServers();
        if (tab == "skills") RenderSkills();
        MasterPane.Visibility = tab == "master" ? Visibility.Visible : Visibility.Collapsed;
        ProfilesPane.Visibility = tab == "profiles" ? Visibility.Visible : Visibility.Collapsed;
        CodingPane.Visibility = tab == "coding" ? Visibility.Visible : Visibility.Collapsed;
        SkillsPane.Visibility = tab == "skills" ? Visibility.Visible : Visibility.Collapsed;
        McpPane.Visibility = tab == "mcp" ? Visibility.Visible : Visibility.Collapsed;
        WorkflowsPane.Visibility = tab == "workflows" ? Visibility.Visible : Visibility.Collapsed;
        ApprovalsPane.Visibility = tab == "approvals" ? Visibility.Visible : Visibility.Collapsed;
        KnowledgePane.Visibility = tab == "knowledge" ? Visibility.Visible : Visibility.Collapsed;

        TabMasterBtn.Style = (Style)Application.Current.Resources[tab == "master" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabProfilesBtn.Style = (Style)Application.Current.Resources[tab == "profiles" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabCodingBtn.Style = (Style)Application.Current.Resources[tab == "coding" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabSkillsBtn.Style = (Style)Application.Current.Resources[tab == "skills" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabMcpBtn.Style = (Style)Application.Current.Resources[tab == "mcp" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabWorkflowsBtn.Style = (Style)Application.Current.Resources[tab == "workflows" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabApprovalsBtn.Style = (Style)Application.Current.Resources[tab == "approvals" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabKnowledgeBtn.Style = (Style)Application.Current.Resources[tab == "knowledge" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
    }

    public async Task RefreshAsync()
    {
        UpdateSupervisorText();
        RenderProfiles();
        RenderSkills();
        RenderMcpServers();
        RenderWorkflowsAndAutomation();
        RenderApprovals();
        await RenderSavedTasksAsync();
        await RenderKnowledgeAndToolsAsync();
    }

    private void UpdateSupervisorText()
    {
        var l = _host.AgentSupervisor.Limits;
        bool stopped = _host.AgentSupervisor.IsGloballyStopped;
        SupervisorStatusText.Text = stopped
            ? "Supervisor: GLOBALER STOPP AKTIV — keine neuen Tool-Aufrufe möglich."
            : $"Supervisor: Bereit · Limits: max. {l.MaxRuntimeSeconds}s / {l.MaxToolCalls} Tools / {l.MaxTokens:N0} Tokens / ${l.MaxCostUsd:0.00}";
        ResetStopBtn.Visibility = stopped ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tab }) SelectTab(tab);
    }

    private void OnGlobalStopClick(object sender, RoutedEventArgs e)
    {
        _host.SetEmergencyStop(true);
        _host.ShowToast("Globaler Agenten-Stopp ausgelöst.");
    }

    private void OnResetStopClick(object sender, RoutedEventArgs e)
    {
        _host.SetEmergencyStop(false);
        _host.ShowToast("Supervisor wieder freigegeben.");
    }

    private void OnPlanOnlyClick(object sender, RoutedEventArgs e)
    {
        string goal = GoalBox.Text.Trim();
        if (string.IsNullOrEmpty(goal)) { _host.ShowToast("Bitte zuerst eine Aufgabe eingeben."); return; }
        _currentPlan = _host.MasterAgent.CreatePlan(goal, _host.Settings.ActiveProjectId, activeModel: _host.Settings.ActiveModel is { Length: > 0 } m ? m : "nox-local-tools-v1");
        RenderActivePlan();
    }

    private async void OnRunPlanClick(object sender, RoutedEventArgs e)
    {
        string goal = GoalBox.Text.Trim();
        if (_currentPlan is null || (!string.IsNullOrEmpty(goal) && !string.Equals(_currentPlan.Goal, goal, StringComparison.Ordinal)))
        {
            if (string.IsNullOrEmpty(goal)) { _host.ShowToast("Bitte zuerst eine Aufgabe eingeben."); return; }
            _currentPlan = _host.MasterAgent.CreatePlan(goal, _host.Settings.ActiveProjectId, activeModel: _host.Settings.ActiveModel is { Length: > 0 } m ? m : "nox-local-tools-v1");
        }

        _currentPlan = await _host.MasterAgent.ExecuteSafePlanAsync(_currentPlan, PermissionLevel.Level1SafeLocal);
        RenderActivePlan();
        RenderApprovals();
        await RenderSavedTasksAsync();
        _host.ShowToast($"Aufgabe: {_currentPlan.RunState}");
    }

    private void RenderActivePlan()
    {
        ActivePlanPanel.Children.Clear();
        if (_currentPlan is null)
        {
            ActivePlanPanel.Children.Add(MakeMuted("Noch kein aktiver Plan. Gib oben ein Ziel ein."));
            return;
        }

        var agent = NoxAgentProfiles.GetById(_currentPlan.ActiveAgentId);
        ActivePlanPanel.Children.Add(MakeCard(
            $"{_currentPlan.Goal}",
            $"Agent: {agent.DisplayName} · Modell: {_currentPlan.ModelUsed} · Status: {_currentPlan.RunState} · Tools: {_currentPlan.ToolCallsUsed}",
            highlight: true));

        foreach (var step in _currentPlan.Steps)
        {
            string icon = step.IsCompleted ? "✓" : "○";
            string detail = string.IsNullOrWhiteSpace(step.OutputSummary)
                ? (step.ToolId is null ? "Ohne Tool" : $"Tool: {step.ToolId}{(step.RequiresConfirmation ? " (Freigabe nötig)" : "")}")
                : step.OutputSummary;
            ActivePlanPanel.Children.Add(MakeCard($"{icon} [{step.Phase}] {step.Title}", detail));
        }
    }

    private async Task RenderSavedTasksAsync()
    {
        SavedTasksPanel.Children.Clear();
        SavedTasksPanel.Children.Add(new TextBlock { Text = "Persistente Aufgaben (SQLite)", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] });
        var tasks = await _host.MemoryStore.GetAgentTasksAsync();
        if (tasks.Count == 0) { SavedTasksPanel.Children.Add(MakeMuted("Keine gespeicherten Agenten-Aufgaben.")); return; }
        foreach (var t in tasks.Take(10))
        {
            SavedTasksPanel.Children.Add(MakeCard($"{t.Goal}", $"Status: {t.RunState} · Phase: {t.CurrentPhase} · {t.UpdatedAtUtc.ToLocalTime():dd.MM. HH:mm}"));
        }
    }

    private void RenderProfiles()
    {
        ProfilesListPanel.Children.Clear();
        ProfilesListPanel.Children.Add(MakeMuted("12 spezialisierte Agentenprofile (keine erfundenen eigenen KI-Modelle; alle nutzen denselben Permission Broker)."));
        foreach (var p in NoxAgentProfiles.All)
        {
            ProfilesListPanel.Children.Add(MakeCard(
                $"{p.DisplayName}  ·  Max: {p.MaxDefaultPermission}",
                $"{p.Description}\nFokus: {p.SystemFocus}\nTools: {string.Join(", ", p.AllowedToolIds)}"));
        }
    }

    private async void OnGitStatusClick(object sender, RoutedEventArgs e)
    {
        string repo = CodingRepoBox.Text.Trim();
        var (ok, output) = await SafeCodeExecutionGuard.RunGitReadOnlyAsync(repo, ["status", "--short", "--branch"]);
        CodingOutputText.Text = ok ? output : $"Fehler: {output}";
    }

    private async void OnGitDiffClick(object sender, RoutedEventArgs e)
    {
        string repo = CodingRepoBox.Text.Trim();
        var (ok, output) = await SafeCodeExecutionGuard.RunGitReadOnlyAsync(repo, ["diff", "--stat"]);
        CodingOutputText.Text = ok ? (string.IsNullOrWhiteSpace(output) ? "Keine uncommitteten Änderungen." : output) : $"Fehler: {output}";
    }

    private void OnCheckCommandClick(object sender, RoutedEventArgs e)
    {
        string sample = CodingRepoBox.Text.Trim();
        bool safe = SafeCodeExecutionGuard.IsCommandSafeToPreview(sample, out string reason);
        CodingOutputText.Text = safe
            ? "SafeCodeExecutionGuard: Keine blockierten Befehlsmuster erkannt. Alle Ausführungen nutzen strukturierte ArgumentList (kein Shell-String-Zusammenbau)."
            : $"BLOCKIERT: {reason}";
    }

    private void OnReloadSkillsClick(object sender, RoutedEventArgs e)
    {
        string? dir = NoxAppHost.FindSkillsDirectory();
        if (dir is not null) _host.SkillEngine.LoadFromDirectory(dir);
        RenderSkills();
        _host.ShowToast($"{_host.SkillEngine.GetSkills().Count} Skills geladen.");
    }

    private void RenderSkills()
    {
        var skills = _host.SkillEngine.GetSkills();
        SkillsHeaderText.Text = $"Geladene Skills: {skills.Count} (manifest.json + SKILL.md · automatischer Sicherheitsscan aktiv)";
        SkillsListPanel.Children.Clear();
        if (skills.Count == 0) { SkillsListPanel.Children.Add(MakeMuted("Kein skills/-Ordner gefunden.")); return; }

        foreach (var s in skills)
        {
            var report = NoxSkillEngine.ValidateSkillSafety(s);
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(145, 22, 25, 33)),
                BorderBrush = report.IsSafeToEnable ? (Brush)Application.Current.Resources["NoxRimBorderBrush"] : (Brush)Application.Current.Resources["NoxWarningBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 10, 12, 10)
            };
            var grid = new Grid { ColumnSpacing = 10 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var sp = new StackPanel { Spacing = 2 };
            sp.Children.Add(new TextBlock { Text = $"{s.Name} v{s.Version} [{s.Category}] — {(report.IsSafeToEnable ? "Geprüft OK" : "BLOCKIERT")}", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] });
            sp.Children.Add(new TextBlock { Text = $"{s.Description}\nMax-Hinweis: {s.MaxPermissionHint} · Ausführbarer Code: {(s.ContainsExecutableCode ? "Ja (Freigabe nötig)" : "Nein")}", FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"] });
            Grid.SetColumn(sp, 0);

            var toggle = new ToggleSwitch { IsOn = s.IsEnabled, IsEnabled = report.IsSafeToEnable && !report.RequiresManualCodeApproval, OnContent = "Aktiv", OffContent = "Aus", VerticalAlignment = VerticalAlignment.Center };
            toggle.Toggled += (_, _) => _host.SkillEngine.SetEnabled(s.SkillId, toggle.IsOn);
            Grid.SetColumn(toggle, 1);

            grid.Children.Add(sp);
            grid.Children.Add(toggle);
            card.Child = grid;
            SkillsListPanel.Children.Add(card);
        }
    }

    private void OnAddMcpServerClick(object sender, RoutedEventArgs e)
    {
        string name = McpNameBox.Text.Trim();
        string cmd = McpCmdBox.Text.Trim();
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(cmd)) { _host.ShowToast("Bitte Name und lokalen Befehl angeben."); return; }

        _host.McpServers.Add(new NoxMcpServerConfig(
            Guid.NewGuid().ToString("N")[..8], name, "stdio", cmd, McpArgsBox.Text.Trim(),
            Enabled: false, IsLocalStdio: true, PermissionLevel.Level0ReadInfo));
        McpNameBox.Text = ""; McpCmdBox.Text = ""; McpArgsBox.Text = "";
        RenderMcpServers();
    }

    private void RenderMcpServers()
    {
        McpListPanel.Children.Clear();
        if (_host.McpServers.Count == 0)
        {
            McpListPanel.Children.Add(MakeMuted("Noch keine MCP-Server konfiguriert. Es werden niemals ungefragt externe Verbindungen aufgebaut."));
            return;
        }
        foreach (var srv in _host.McpServers.ToList())
        {
            _host.ActiveMcpClients.TryGetValue(srv.ServerId, out var client);
            bool connected = client?.IsConnected == true;
            bool stopped = _host.ControlPlane.EmergencyStopActive;
            string state = !srv.Enabled ? "Deaktiviert" : connected ? "Verbunden" : "Getrennt";
            var card = MakeCard(SecretRedactor.Redact($"{srv.DisplayName} · {state}"),
                SecretRedactor.Redact($"{srv.CommandOrUrl} · {srv.Transport} · {srv.MaxPermissionCeiling}"));
            var panel = (StackPanel)card.Child;
            if (connected)
            {
                panel.Children.Add(MakeMuted(SecretRedactor.Redact("Werkzeuge · " + string.Join(", ", client!.DiscoveredTools.Select(t => t.ToolName)))));
                panel.Children.Add(MakeMuted(SecretRedactor.Redact("Ressourcen · " + string.Join(", ", client.DiscoveredResources.Select(r => r.Name)))));
            }

            var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 6, 0, 0) };
            Button AddButton(string label)
            {
                var button = new Button { Content = label, Style = (Style)Application.Current.Resources["NoxPillButtonStyle"], Padding = new Thickness(10, 4, 10, 4), FontSize = 11 };
                controls.Children.Add(button);
                return button;
            }
            void Disconnect()
            {
                if (_host.ActiveMcpClients.TryRemove(srv.ServerId, out var active)) active.Dispose();
            }
            void Replace(NoxMcpServerConfig next)
            {
                Disconnect();
                int index = _host.McpServers.IndexOf(srv);
                if (index >= 0) _host.McpServers[index] = next;
                RenderMcpServers();
            }

            var connect = AddButton(connected ? "Trennen" : "Verbinden");
            connect.IsEnabled = srv.Enabled && !stopped;
            connect.Click += async (_, _) =>
            {
                Disconnect();
                if (connected || _host.ControlPlane.EmergencyStopActive) { RenderMcpServers(); return; }
                connect.IsEnabled = false;
                var pending = new McpStdioClient(srv, _host.PermissionBroker);
                _host.ActiveMcpClients[srv.ServerId] = pending;
                var timer = System.Diagnostics.Stopwatch.StartNew();
                var (ok, message) = await pending.ConnectAndDiscoverAsync(_host.AgentSupervisor.GlobalStopToken);
                if (!_host.ActiveMcpClients.TryGetValue(srv.ServerId, out var current) || current != pending)
                {
                    pending.Dispose();
                    return;
                }
                if (!ok) Disconnect();
                _host.McpInspector.Record(Guid.NewGuid().ToString("N")[..8], "local-stdio", srv.ServerId, "initialize", ok, timer.ElapsedMilliseconds, message);
                _host.ShowToast(message);
                RenderMcpServers();
            };
            AddButton(srv.Enabled ? "Deaktivieren" : "Aktivieren").Click += (_, _) => Replace(srv with { Enabled = !srv.Enabled });
            bool discoveryOnly = srv.MaxPermissionCeiling == PermissionLevel.Level0ReadInfo;
            AddButton(discoveryOnly ? "Aufrufe mit Bestätigung erlauben" : "Nur Erkennung").Click += (_, _) =>
                Replace(srv with { MaxPermissionCeiling = discoveryOnly ? PermissionLevel.Level2AuthorizedFileOrApp : PermissionLevel.Level0ReadInfo });
            AddButton("Entfernen").Click += (_, _) =>
            {
                Disconnect();
                _host.McpServers.Remove(srv);
                RenderMcpServers();
            };
            panel.Children.Add(controls);
            McpListPanel.Children.Add(card);
        }
    }

    private void RenderWorkflowsAndAutomation()
    {
        WorkflowsListPanel.Children.Clear();
        WorkflowsListPanel.Children.Add(new TextBlock { Text = "Workflow-Vorlagen", FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] });
        foreach (var wf in NoxWorkflowCatalog.DefaultTemplates)
        {
            WorkflowsListPanel.Children.Add(MakeCard($"{wf.Name} ({wf.Steps.Count} Schritte)", $"{wf.Description}\nSchritte: {string.Join(" → ", wf.Steps.Select(s => s.Title))}"));
        }

        WorkflowsListPanel.Children.Add(new TextBlock { Text = "Automatisierungsregeln (Idempotenz-Schutz aktiv)", FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"], Margin = new Thickness(0, 8, 0, 0) });
        foreach (var r in _host.AutomationEngine.GetRules())
        {
            WorkflowsListPanel.Children.Add(MakeCard($"{r.Name} [{(r.Enabled ? "Aktiv" : "Aus")}]", $"Trigger: {r.TriggerType} ({r.ScheduleOrEvent}) · Recht: {r.RequiredPermission}"));
        }
    }

    private void RenderApprovals()
    {
        ApprovalsListPanel.Children.Clear();
        var list = _host.AgentSupervisor.GetApprovals();
        if (list.Count == 0) { ApprovalsListPanel.Children.Add(MakeMuted("Keine ausstehenden Berechtigungsanfragen.")); return; }

        foreach (var req in list)
        {
            var card = new Border { Background = new SolidColorBrush(Color.FromArgb(145, 22, 25, 33)), BorderBrush = (Brush)Application.Current.Resources["NoxVioletEdgeBrush"], BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 10, 12, 10) };
            var sp = new StackPanel { Spacing = 6 };
            sp.Children.Add(new TextBlock { Text = $"{req.ActionSummary}  [{req.Decision}]", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] });
            sp.Children.Add(new TextBlock { Text = $"Agent: {req.AgentId} · Tool: {req.ToolId} · Ziel: {req.TargetResource} · Risiko: {req.RiskClass} · Reversibel: {(req.IsReversible ? "Ja" : "Nein")} · Transfer: {req.DataTransferNote}", FontSize = 11, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"] });

            if (req.Decision == NoxApprovalDecision.Pending)
            {
                var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                var allowOnce = new Button { Content = "Einmal erlauben", Style = (Style)Application.Current.Resources["NoxPrimaryButtonStyle"], Padding = new Thickness(10, 4, 10, 4), FontSize = 11 };
                allowOnce.Click += (_, _) => { _host.AgentSupervisor.DecideApproval(req.RequestId, NoxApprovalDecision.Approved, NoxApprovalScope.Once, userTriggered: true); RenderApprovals(); };
                var deny = new Button { Content = "Ablehnen", Style = (Style)Application.Current.Resources["NoxPillButtonStyle"], Padding = new Thickness(10, 4, 10, 4), FontSize = 11 };
                deny.Click += (_, _) => { _host.AgentSupervisor.DecideApproval(req.RequestId, NoxApprovalDecision.Denied, null, userTriggered: true); RenderApprovals(); };
                btns.Children.Add(allowOnce);
                btns.Children.Add(deny);
                sp.Children.Add(btns);
            }
            card.Child = sp;
            ApprovalsListPanel.Children.Add(card);
        }
    }

    private async Task RenderKnowledgeAndToolsAsync()
    {
        KnowledgeListPanel.Children.Clear();
        KnowledgeListPanel.Children.Add(MakeCard("Agent Learning Foundation (Klarstellung)", NoxLearningGuard.ExplicitClarification));
        KnowledgeListPanel.Children.Add(new TextBlock { Text = $"Tool Registry 2.0 ({_host.ToolMetadataCatalog.GetAll().Count} Werkzeuge)", FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"], Margin = new Thickness(0, 6, 0, 0) });
        foreach (var meta in _host.ToolMetadataCatalog.GetAll())
        {
            KnowledgeListPanel.Children.Add(MakeCard($"{meta.ToolId} v{meta.Version} [{meta.Origin} / {meta.RiskClass}]", $"{meta.Description} · Max/Aufgabe: {meta.MaxCallsPerTask} · Timeout: {meta.TimeoutSeconds}s"));
        }

        var entries = await _host.MemoryStore.GetKnowledgeEntriesAsync();
        if (entries.Count > 0)
        {
            KnowledgeListPanel.Children.Add(new TextBlock { Text = "Projektwissen", FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] });
            foreach (var k in entries) KnowledgeListPanel.Children.Add(MakeCard($"{k.Title} (v{k.Version})", $"{k.Content}\nQuelle: {k.SourceLabel}"));
        }
    }

    private static Border MakeCard(string title, string body, bool highlight = false)
    {
        var b = new Border
        {
            Background = new SolidColorBrush(highlight ? Color.FromArgb(72, 67, 140, 255) : Color.FromArgb(145, 22, 25, 33)),
            BorderBrush = highlight ? (Brush)Application.Current.Resources["NoxIceBlueBrush"] : (Brush)Application.Current.Resources["NoxRimBorderBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12, 9, 12, 9)
        };
        var sp = new StackPanel { Spacing = 2 };
        sp.Children.Add(new TextBlock { Text = title, FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"], TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = body, FontSize = 11.5, Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"], TextWrapping = TextWrapping.Wrap });
        b.Child = sp;
        return b;
    }

    private static TextBlock MakeMuted(string text) => new()
    {
        Text = text,
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
    };
}
