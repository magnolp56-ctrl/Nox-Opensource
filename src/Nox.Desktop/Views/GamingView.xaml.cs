using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts.Platform;
using Nox.Contracts.Sdk;
using Nox.Desktop.Services;
using Nox.Gaming;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class GamingView : UserControl
{
    private readonly NoxAppHost _host;

    public GamingView(NoxAppHost host)
    {
        InitializeComponent();
        _host = host;
    }

    public async Task RefreshAsync()
    {
        bool active = _host.GamingMonitor.IsGamingModeActive;
        ToggleGamingModeBtn.Content = active ? "Gaming-Modus beenden" : "Gaming-Modus aktivieren";

        GameSessionSnapshot? session = _host.GamingMonitor.ActiveSession;
        if (session is not null)
        {
            GamingStatusText.Text = $"Spiel aktiv: {session.Profile.DisplayName} (PID {session.ProcessId}) · Modus: {(active ? "Gaming-Modus aktiv" : "Standard")}";
            GamingCpuBaseText.Text = string.Create(CultureInfo.GetCultureInfo("de-DE"), $"Baseline bei Start: {session.BaselineCpuPercent:0.0} %");
            GamingRamBaseText.Text = string.Create(CultureInfo.GetCultureInfo("de-DE"), $"Baseline bei Start: {session.BaselineRamPercent:0.0} %");
        }
        else
        {
            GamingStatusText.Text = active
                ? "Nox Gaming-Modus ist manuell aktiv (Animationen & Ambient-Effekte reduziert)."
                : "Keine aktive Spielsitzung erkannt. Überwachung bereit (Roblox & konfigurierte Profile).";
            GamingCpuBaseText.Text = "Baseline: —";
            GamingRamBaseText.Text = "Baseline: —";
        }

        RenderProfiles();
        RenderProcesses();
        SystemTelemetrySnapshot snap = await _host.HardwareMonitor.CaptureSnapshotAsync();
        UpdateTelemetry(snap);
    }

    public void UpdateTelemetry(SystemTelemetrySnapshot snap)
    {
        GamingCpuText.Text = string.Create(CultureInfo.GetCultureInfo("de-DE"), $"{snap.Cpu.UsagePercent:0.0} %");
        GamingRamText.Text = string.Create(CultureInfo.GetCultureInfo("de-DE"), $"{snap.Memory.UsagePercent:0.0} %");
        GpuSnapshot? gpu = snap.Gpus.Count > 0 ? snap.Gpus[0] : null;
        if (gpu?.UsagePercent is double pct)
        {
            GamingGpuText.Text = string.Create(CultureInfo.GetCultureInfo("de-DE"), $"{pct:0.0} %");
            GamingGpuNoteText.Text = gpu.Name;
        }
        else
        {
            GamingGpuText.Text = "Sampling…";
            GamingGpuNoteText.Text = gpu?.Name ?? "Kein GPU-Counter verfügbar";
        }
    }

    private void RenderProfiles()
    {
        ProfilesListPanel.Children.Clear();
        foreach (GameProfile p in _host.Settings.GameProfiles)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(140, 22, 25, 33)),
                BorderBrush = (Brush)Application.Current.Resources["NoxRimBorderBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 8, 12, 8)
            };

            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = $"{p.DisplayName} ({p.LauncherSource})",
                FontSize = 13,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"]
            });
            sp.Children.Add(new TextBlock
            {
                Text = $"Prozess: {p.ProcessName}.exe · Auto-Modus: {(p.AutoEnableGamingMode ? "Ja" : "Fragen")} · {(p.Enabled ? "Aktiv" : "Pausiert")}",
                FontSize = 11,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
            Grid.SetColumn(sp, 0);

            var toggleBtn = new Button
            {
                Content = p.Enabled ? "Pausieren" : "Aktivieren",
                Style = (Style)Application.Current.Resources["NoxPillButtonStyle"],
                Padding = new Thickness(10, 4, 10, 4),
                FontSize = 11
            };
            toggleBtn.Click += async (_, _) =>
            {
                List<GameProfile> next = _host.Settings.GameProfiles
                    .Select(x => x.Id == p.Id ? x with { Enabled = !x.Enabled } : x)
                    .ToList();
                await _host.UpdateSettingsAsync(_host.Settings with { GameProfiles = next });
                RenderProfiles();
            };
            Grid.SetColumn(toggleBtn, 1);

            var delBtn = new Button
            {
                Content = "Entfernen",
                Style = (Style)Application.Current.Resources["NoxPillButtonStyle"],
                Padding = new Thickness(10, 4, 10, 4),
                FontSize = 11
            };
            delBtn.Click += async (_, _) =>
            {
                List<GameProfile> next = _host.Settings.GameProfiles.Where(x => x.Id != p.Id).ToList();
                await _host.UpdateSettingsAsync(_host.Settings with { GameProfiles = next });
                RenderProfiles();
            };
            Grid.SetColumn(delBtn, 2);

            grid.Children.Add(sp);
            grid.Children.Add(toggleBtn);
            grid.Children.Add(delBtn);
            card.Child = grid;
            ProfilesListPanel.Children.Add(card);
        }
    }

    private void RenderProcesses()
    {
        TopProcessesPanel.Children.Clear();
        foreach (RunningProcessInfo proc in _host.ProcessMonitor.GetRunningProcesses(8))
        {
            TopProcessesPanel.Children.Add(new TextBlock
            {
                Text = string.Create(CultureInfo.GetCultureInfo("de-DE"), $"• {proc.ProcessName} (PID {proc.ProcessId}) — {proc.WorkingSetBytes / (1024d * 1024d):0.0} MB RAM"),
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"]
            });
        }
    }

    private async void OnToggleGamingModeClick(object sender, RoutedEventArgs e)
    {
        if (_host.GamingMonitor.IsGamingModeActive)
        {
            await _host.UpdateSettingsAsync(_host.GamingMonitor.DeactivateGamingMode(_host.Settings));
            _host.ShowToast("Gaming-Modus beendet — vorherige Einstellungen wiederhergestellt.");
        }
        else
        {
            await _host.UpdateSettingsAsync(_host.GamingMonitor.ActivateGamingMode(_host.Settings));
            _host.ShowToast("Gaming-Modus aktiviert (Animationen & Effekte reduziert).");
        }
        await RefreshAsync();
    }

    private async void OnScanNowClick(object sender, RoutedEventArgs e)
    {
        GameSessionSnapshot? snap = await _host.GamingMonitor.PollAsync(_host.Settings.GameProfiles);
        _host.ShowToast(snap is not null ? $"Spiel erkannt: {snap.Profile.DisplayName}" : "Aktuell kein konfiguriertes Spiel aktiv.");
        await RefreshAsync();
    }

    private async void OnAddProfileClick(object sender, RoutedEventArgs e)
    {
        string name = NewGameNameBox.Text.Trim();
        string proc = NewGameProcessBox.Text.Trim().Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(proc))
        {
            _host.ShowToast("Bitte Spielname und Prozessname angeben.");
            return;
        }

        List<GameProfile> next = [.. _host.Settings.GameProfiles, new GameProfile(
            Guid.NewGuid().ToString("N")[..8], name, proc, "Custom", NewGameAutoCheck.IsChecked == true, Enabled: true)];
        await _host.UpdateSettingsAsync(_host.Settings with { GameProfiles = next });
        NewGameNameBox.Text = string.Empty;
        NewGameProcessBox.Text = string.Empty;
        RenderProfiles();
        _host.ShowToast($"Spielprofil „{name}“ gespeichert.");
    }
}
