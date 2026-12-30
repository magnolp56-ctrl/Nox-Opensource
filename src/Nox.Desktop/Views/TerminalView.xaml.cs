using System.Globalization;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Nox.Desktop.Services;
using Nox.Platform.Windows;
using Windows.System;

namespace Nox.Desktop.Views;

public sealed partial class TerminalView : UserControl, IDisposable
{
    private sealed class TerminalTab(NoxShellProfile profile, WindowsTerminalSession session)
    {
        public string Title { get; } = profile.DisplayName;
        public NoxShellProfile Profile { get; } = profile;
        public WindowsTerminalSession Session { get; } = session;
        public StringBuilder Buffer { get; } = new();
        public List<string> History { get; } = [];
        public int HistoryCursor { get; set; } = -1;
    }

    private readonly NoxAppHost _host;
    private readonly IReadOnlyList<NoxShellProfile> _profiles;
    private readonly List<TerminalTab> _tabs = [];
    private int _activeIndex;
    private double _fontSize;
    private bool _splitEnabled;

    public TerminalView(NoxAppHost host)
    {
        _host = host;
        InitializeComponent();

        _fontSize = Math.Clamp(_host.Settings.TerminalFontSize, 10, 22);
        OutputBox.FontSize = _fontSize;
        CommandInputBox.FontSize = _fontSize;

        _profiles = WindowsTerminalSession.DiscoverInstalledProfiles();
        foreach (NoxShellProfile p in _profiles)
        {
            ProfileCombo.Items.Add(new ComboBoxItem { Content = p.DisplayName, Tag = p.Id });
        }

        if (_profiles.Count > 0)
        {
            ProfileCombo.SelectedIndex = 0;
            StartNewTab(_profiles[0]);
        }
        else
        {
            OutputBox.Text = "Keine unterstützte Shell gefunden.";
        }
    }

    private void StartNewTab(NoxShellProfile profile)
    {
        var session = new WindowsTerminalSession(profile);
        var tab = new TerminalTab(profile, session);
        tab.Buffer.AppendLine(CultureInfo.InvariantCulture, $"Nox Terminal · {profile.DisplayName} ({profile.ExecutablePath})");
        tab.Buffer.AppendLine("Hinweis: Standard-Benutzerrechte (kein Auto-Admin). Für interaktive Fullscreen-TUIs nutze optional Windows Terminal.\n");

        session.OutputReceived += chunk =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (tab.Buffer.Length > 64_000) tab.Buffer.Remove(0, tab.Buffer.Length - 48_000);
                tab.Buffer.Append(chunk);
                if (_tabs.ElementAtOrDefault(_activeIndex) == tab)
                {
                    OutputBox.Text = tab.Buffer.ToString();
                    OutputScroll.ChangeView(null, OutputScroll.ScrollableHeight, null, disableAnimation: true);
                }
            });
        };

        session.ProcessExited += code =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                tab.Buffer.AppendLine(CultureInfo.InvariantCulture, $"\n[Sitzung beendet — ExitCode {code}]");
                if (_tabs.ElementAtOrDefault(_activeIndex) == tab)
                {
                    OutputBox.Text = tab.Buffer.ToString();
                }
            });
        };

        try
        {
            session.Start();
        }
        catch (Exception ex)
        {
            tab.Buffer.AppendLine(CultureInfo.InvariantCulture, $"[Startfehler: {ex.Message}]");
        }

        _tabs.Add(tab);
        _activeIndex = _tabs.Count - 1;
        RenderTabs();
        DisplayActiveTab();
    }

    private void RenderTabs()
    {
        TabsPanel.Children.Clear();
        for (int i = 0; i < _tabs.Count; i++)
        {
            int idx = i;
            TerminalTab tab = _tabs[i];
            bool active = i == _activeIndex;
            var btn = new Button
            {
                Content = $"{tab.Title}{(tab.Session.IsRunning ? " ●" : "")}",
                Padding = new Thickness(10, 4, 10, 4),
                FontSize = 11,
                Style = (Style)Application.Current.Resources[active ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"]
            };
            btn.Click += (_, _) =>
            {
                _activeIndex = idx;
                RenderTabs();
                DisplayActiveTab();
            };
            TabsPanel.Children.Add(btn);
        }
    }

    private void DisplayActiveTab()
    {
        TerminalTab? tab = _tabs.ElementAtOrDefault(_activeIndex);
        if (tab is null) return;
        OutputBox.Text = tab.Buffer.ToString();
        PromptLabel.Text = tab.Profile.Id switch
        {
            "cmd" => "CMD >",
            "git-bash" or "wsl" => "$",
            _ => "PS >"
        };
        StatusText.Text = $"Aktiv: {tab.Profile.DisplayName} · Verzeichnis: {tab.Session.WorkingDirectory} · Keine automatische Admin-Ausführung.";
    }

    private async Task ExecuteCurrentInputAsync()
    {
        TerminalTab? tab = _tabs.ElementAtOrDefault(_activeIndex);
        string cmd = CommandInputBox.Text;
        if (tab is null || string.IsNullOrWhiteSpace(cmd)) return;

        CommandInputBox.Text = string.Empty;
        tab.History.Add(cmd);
        tab.HistoryCursor = tab.History.Count;
        tab.Buffer.AppendLine(CultureInfo.InvariantCulture, $"\n> {cmd}");
        OutputBox.Text = tab.Buffer.ToString();
        if (_splitEnabled) RefreshSplitHistory();

        if (!tab.Session.IsRunning)
        {
            tab.Buffer.AppendLine("[Sitzung läuft nicht — starte neuen Tab für eine frische Shell.]");
            OutputBox.Text = tab.Buffer.ToString();
            return;
        }

        await tab.Session.SendCommandAsync(cmd);
    }

    private async void OnRunClick(object sender, RoutedEventArgs e) => await ExecuteCurrentInputAsync();

    private async void OnCommandKeyDown(object sender, KeyRoutedEventArgs e)
    {
        TerminalTab? tab = _tabs.ElementAtOrDefault(_activeIndex);
        if (e.Key == VirtualKey.Enter)
        {
            await ExecuteCurrentInputAsync();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Up && tab is { History.Count: > 0 })
        {
            tab.HistoryCursor = Math.Max(0, tab.HistoryCursor - 1);
            CommandInputBox.Text = tab.History[tab.HistoryCursor];
            CommandInputBox.SelectionStart = CommandInputBox.Text.Length;
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Down && tab is { History.Count: > 0 })
        {
            tab.HistoryCursor = Math.Min(tab.History.Count, tab.HistoryCursor + 1);
            CommandInputBox.Text = tab.HistoryCursor < tab.History.Count ? tab.History[tab.HistoryCursor] : string.Empty;
            CommandInputBox.SelectionStart = CommandInputBox.Text.Length;
            e.Handled = true;
        }
    }

    private void OnNewTabClick(object sender, RoutedEventArgs e)
    {
        string? id = (ProfileCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        NoxShellProfile profile = _profiles.FirstOrDefault(p => p.Id == id) ?? _profiles[0];
        StartNewTab(profile);
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        TerminalTab? tab = _tabs.ElementAtOrDefault(_activeIndex);
        if (tab is null) return;
        tab.Buffer.Clear();
        OutputBox.Text = string.Empty;
    }

    private void OnKillClick(object sender, RoutedEventArgs e)
    {
        TerminalTab? tab = _tabs.ElementAtOrDefault(_activeIndex);
        tab?.Session.Kill();
        _host.ShowToast("Shell-Prozess gestoppt.");
        RenderTabs();
    }

    private void OnAskAiExplainClick(object sender, RoutedEventArgs e)
    {
        TerminalTab? tab = _tabs.ElementAtOrDefault(_activeIndex);
        if (tab is null) return;
        string tail = tab.Buffer.ToString();
        if (tail.Length > 1200) tail = tail[^1200..];
        _host.RequestQuickPrompt(
            $"Erkläre die letzte Ausgabe/Fehlermeldung aus dem Nox Terminal und schlage sichere nächste Schritte vor (NICHT automatisch ausführen):\n\n{tail}",
            isUntrustedOrigin: true,
            untrustedSourceLabel: "NoxTerminal");
    }

    private void OnFontDownClick(object sender, RoutedEventArgs e) => SetFontSize(_fontSize - 1);
    private void OnFontUpClick(object sender, RoutedEventArgs e) => SetFontSize(_fontSize + 1);

    private void OnToggleSplitClick(object sender, RoutedEventArgs e)
    {
        _splitEnabled = !_splitEnabled;
        SplitColumn.Width = _splitEnabled ? new GridLength(0.55, GridUnitType.Star) : new GridLength(0);
        SplitPaneBorder.Visibility = _splitEnabled ? Visibility.Visible : Visibility.Collapsed;
        SplitBtn.Style = (Style)Application.Current.Resources[_splitEnabled ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        if (_splitEnabled) RefreshSplitHistory();
    }

    private void RefreshSplitHistory()
    {
        TerminalTab? tab = _tabs.ElementAtOrDefault(_activeIndex);
        if (tab is null) return;
        SplitHistoryBox.Text = tab.History.Count == 0
            ? "Noch keine Befehle in diesem Tab."
            : string.Join(Environment.NewLine, tab.History.Select((h, i) => $"{i + 1,2}: {h}"));
    }

    private void SetFontSize(double size)
    {
        _fontSize = Math.Clamp(size, 10, 22);
        OutputBox.FontSize = _fontSize;
        CommandInputBox.FontSize = _fontSize;
    }

    public void Dispose()
    {
        foreach (TerminalTab tab in _tabs)
        {
            tab.Session.Dispose();
        }
        _tabs.Clear();
    }
}
