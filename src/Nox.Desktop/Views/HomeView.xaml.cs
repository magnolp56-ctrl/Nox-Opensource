using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Contracts.Memory;
using Nox.Contracts.Platform;
using Nox.Core;
using Nox.Desktop.Services;
using Windows.System;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class HomeView : UserControl
{
    private readonly NoxAppHost _host;
    private CultureInfo CurrentCulture =>
        _host.Settings.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase)
            ? CultureInfo.GetCultureInfo("en-US")
            : CultureInfo.GetCultureInfo("de-DE");

    public HomeView(NoxAppHost host)
    {
        InitializeComponent();
        _host = host;
        BuildWeekCalendar();
        _ = RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        DateTime now = DateTime.Now;
        CultureInfo culture = CurrentCulture;
        string userDisplayName = string.IsNullOrWhiteSpace(_host.Settings.UserProfile?.DisplayName)
            ? NoxConstants.OwnerDisplayName
            : _host.Settings.UserProfile.DisplayName;
        GreetingText.Text = $"{NoxLocalization.GetGreeting(now, _host.Settings.Language)}, {userDisplayName}";
        DateSubtitleText.Text = now.ToString("dddd, dd. MMMM yyyy", culture);
        HeroClockText.Text = now.ToString("HH:mm", culture);
        HeroStatusText.Text = $"{_host.Settings.PrivacyMode} · {_host.Settings.NetworkMode} · {_host.Settings.PerformanceProfile}";
        SafetySummaryText.Text = $"Windows bleibt vollständig unverändert.\nAutostart: {(_host.AutostartService.IsEnabled() ? "Aktiv" : "Deaktiviert (Standard)")}\nNotfall-Shortcut: {NoxConstants.EmergencyExitHotkeyDisplay}\nSpeicherort: {_host.Paths.RootDirectory}";

        BuildWeekCalendar();

        IReadOnlyList<AppFavoriteEntry> favs = await _host.MemoryStore.GetFavoritesAsync();
        FavoritesPanel.Children.Clear();
        if (favs.Count == 0)
        {
            FavoritesPanel.Children.Add(new TextBlock
            {
                Text = "Noch keine Favoriten angeheftet. Nutze den App-Launcher (★), um Apps hier anzuzeigen.",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
        }
        else
        {
            foreach (AppFavoriteEntry fav in favs.Take(5))
            {
                var btn = new Button
                {
                    Content = fav.DisplayName,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Style = (Style)Application.Current.Resources["NoxPillButtonStyle"]
                };
                btn.Click += async (_, _) =>
                {
                    var app = new InstalledAppEntry(fav.AppId, fav.DisplayName, fav.LaunchTarget, null, "Favorit");
                    if (_host.ProcessLauncher.TryLaunchApp(app, out string err))
                    {
                        await _host.MemoryStore.RecordLaunchAsync(new AppRecentEntry(app.Id, app.DisplayName, app.LaunchTarget, DateTimeOffset.UtcNow, 1));
                        _host.ShowToast($"{app.DisplayName} gestartet.");
                    }
                    else
                    {
                        _host.ShowToast(err);
                    }
                };
                FavoritesPanel.Children.Add(btn);
            }
        }

        IReadOnlyList<AppRecentEntry> recents = await _host.MemoryStore.GetRecentsAsync(5);
        RecentsPanel.Children.Clear();
        if (recents.Count == 0)
        {
            RecentsPanel.Children.Add(new TextBlock
            {
                Text = "Noch keine gestarteten Apps protokolliert.",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
        }
        else
        {
            foreach (AppRecentEntry rec in recents)
            {
                var btn = new Button
                {
                    Content = $"{rec.DisplayName}  ({rec.LaunchCount}×)",
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Style = (Style)Application.Current.Resources["NoxPillButtonStyle"]
                };
                btn.Click += (_, _) =>
                {
                    var app = new InstalledAppEntry(rec.AppId, rec.DisplayName, rec.LaunchTarget, null, "Verlauf");
                    if (!_host.ProcessLauncher.TryLaunchApp(app, out string err))
                    {
                        _host.ShowToast(err);
                    }
                };
                RecentsPanel.Children.Add(btn);
            }
        }
    }

    public void UpdateTelemetry(SystemTelemetrySnapshot snap)
    {
        CultureInfo culture = CurrentCulture;
        HeroClockText.Text = DateTime.Now.ToString("HH:mm", culture);
        CpuMetricText.Text = string.Create(culture, $"{snap.Cpu.UsagePercent:0.0} %");
        CpuBar.Value = snap.Cpu.UsagePercent;
        CpuSubText.Text = snap.Gpus.Count > 0 && snap.Gpus[0].UsagePercent.HasValue
            ? string.Create(culture, $"GPU 3D: {snap.Gpus[0].UsagePercent:0.0} % · {snap.Cpu.LogicalProcessors} Threads")
            : snap.Cpu.ProcessorName;

        double usedGb = snap.Memory.UsedBytes / (1024d * 1024d * 1024d);
        double totalGb = snap.Memory.TotalBytes / (1024d * 1024d * 1024d);
        RamMetricText.Text = string.Create(culture, $"{snap.Memory.UsagePercent:0} %");
        RamBar.Value = snap.Memory.UsagePercent;
        RamSubText.Text = string.Create(culture, $"{usedGb:0.00} / {totalGb:0.00} GB belegt");

        DiskSnapshot? cDrive = snap.Disks.Count > 0 ? snap.Disks[0] : null;
        if (cDrive is not null)
        {
            double freeGb = cDrive.FreeBytes / (1024d * 1024d * 1024d);
            DiskMetricText.Text = $"{freeGb:0.0} GB frei";
            DiskBar.Value = cDrive.UsagePercent;
        }
        NoxRamSubText.Text = $"Nox-Prozess: {snap.NoxProcessWorkingSetBytes / (1024d * 1024d):0.0} MB RAM";

        if (snap.Battery.HasBattery)
        {
            BatteryMetricText.Text = $"{snap.Battery.ChargePercent} %";
            BatteryBar.Value = snap.Battery.ChargePercent;
            PowerSchemeSubText.Text = $"{(snap.Battery.IsOnAcPower ? "Netzbetrieb" : "Akkubetrieb")} · {snap.PowerSchemeName}";
        }
        else
        {
            BatteryMetricText.Text = "Netzbetrieb";
            BatteryBar.Value = 100;
            PowerSchemeSubText.Text = snap.PowerSchemeName;
        }
    }

    private void BuildWeekCalendar()
    {
        WeekCalendarGrid.Children.Clear();
        WeekCalendarGrid.ColumnDefinitions.Clear();
        DateTime today = DateTime.Today;
        int diffToMonday = ((int)today.DayOfWeek + 6) % 7;
        DateTime monday = today.AddDays(-diffToMonday);

        for (int i = 0; i < 7; i++)
        {
            WeekCalendarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            DateTime d = monday.AddDays(i);
            bool isToday = d.Date == today.Date;
            var card = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(8, 10, 8, 10),
                Background = isToday
                    ? new SolidColorBrush(Color.FromArgb(64, 149, 107, 255))
                    : new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderBrush = isToday
                    ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"]
                    : new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(1)
            };
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Spacing = 2 };
            stack.Children.Add(new TextBlock
            {
                Text = d.ToString("ddd", CurrentCulture).TrimEnd('.').ToUpperInvariant(),
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
            stack.Children.Add(new TextBlock
            {
                Text = d.Day.ToString(CurrentCulture),
                FontSize = 18,
                FontWeight = isToday ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = isToday
                    ? (Brush)Application.Current.Resources["NoxIceBlueBrush"]
                    : (Brush)Application.Current.Resources["NoxTextPrimaryBrush"]
            });
            card.Child = stack;
            Grid.SetColumn(card, i);
            WeekCalendarGrid.Children.Add(card);
        }
    }

    private void SubmitPrompt()
    {
        string text = QuickPromptBox.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;
        QuickPromptBox.Text = string.Empty;
        _host.RequestQuickPrompt(text);
    }

    private void OnQuickPromptKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) SubmitPrompt();
    }

    private void OnSendQuickPromptClick(object sender, RoutedEventArgs e) => SubmitPrompt();
    private void OnOpenLauncherClick(object sender, RoutedEventArgs e) => _host.RequestNavigate(NoxViewKind.Launcher);
    private void OnOpenBrowserClick(object sender, RoutedEventArgs e) => _host.RequestNavigate(NoxViewKind.Browser);
    private void OnOpenAiClick(object sender, RoutedEventArgs e) => _host.RequestNavigate(NoxViewKind.Intelligence);
    private void OnOpenGamingClick(object sender, RoutedEventArgs e) => _host.RequestNavigate(NoxViewKind.Gaming);
    private void OnOpenControlClick(object sender, RoutedEventArgs e) => _host.RequestNavigate(NoxViewKind.ControlCenter);
    private void OnOpenSettingsClick(object sender, RoutedEventArgs e) => _host.RequestNavigate(NoxViewKind.Settings);
    private void OnOpenNotesClick(object sender, RoutedEventArgs e)
    {
        if (!NoxAppHost.TryStartNoxNotesApp(out string err)) _host.ShowToast(err);
    }
}
