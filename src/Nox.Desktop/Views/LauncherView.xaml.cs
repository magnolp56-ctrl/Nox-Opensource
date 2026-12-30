using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Contracts.Memory;
using Nox.Contracts.Platform;
using Nox.Desktop.Services;
using Windows.System;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class LauncherView : UserControl
{
    private readonly NoxAppHost _host;
    private List<InstalledAppEntry> _allEntries = [];
    private HashSet<string> _favoriteIds = new(StringComparer.OrdinalIgnoreCase);
    private string _activeSourceFilter = string.Empty;
    private bool _loaded;
    private List<InstalledAppEntry> _currentFiltered = [];

    public LauncherView(NoxAppHost host)
    {
        InitializeComponent();
        _host = host;
    }

    public async Task EnsureLoadedAsync(bool force = false)
    {
        if (_loaded && !force)
        {
            await ReloadFavoritesAsync();
            RenderList();
            return;
        }

        IReadOnlyList<InstalledAppEntry> systemApps = await _host.AppCatalog.GetInstalledAppsAsync(force);
        List<InstalledAppEntry> noxViews =
        [
            new("nox:home", "Nox Home Hub (Dashboard)", "nox://Home", null, "Nox", "Nox-App"),
            new("nox:explorer", "Nox Explorer (Dateimanager)", "nox://Explorer", null, "Nox", "Nox-App"),
            new("nox:terminal", "Nox Terminal (PowerShell/CMD/Git/WSL)", "nox://Terminal", null, "Nox", "Nox-App"),
            new("nox:monitor", "Nox System Monitor (Task-Manager-Alt.)", "nox://SystemMonitor", null, "Nox", "Nox-App"),
            new("nox:browser", "Nox Browser (WebView2)", "nox://Browser", null, "Nox", "Nox-App"),
            new("nox:intelligence", "Nox KI & API Hub", "nox://Intelligence", null, "Nox", "Nox-App"),
            new("nox:notes", "Nox Notes (Markdown & Text)", "nox://Notes", null, "Nox", "Nox-App"),
            new("nox:calculator", "Nox Rechner (Std./Wiss./Einheiten)", "nox://Calculator", null, "Nox", "Nox-App"),
            new("nox:gallery", "Nox Galerie (Bildbetrachter)", "nox://Gallery", null, "Nox", "Nox-App"),
            new("nox:appmanager", "Nox App-Manager (Programme)", "nox://AppManager", null, "Nox", "Nox-App"),
            new("nox:diagnostics", "Nox Diagnose & Protokolle", "nox://Diagnostics", null, "Nox", "Nox-App"),
            new("nox:gaming", "Nox Gaming Engine", "nox://Gaming", null, "Nox", "Nox-App"),
            new("nox:control", "Nox Kontrollzentrum", "nox://ControlCenter", null, "Nox", "Nox-App"),
            new("nox:memory", "Nox Gedächtnis & Audit", "nox://Memory", null, "Nox", "Nox-App"),
            new("nox:settings", "Nox Settings (Systemeinstellungen)", "nox://Settings", null, "Nox", "Nox-App")
        ];

        _allEntries = [.. noxViews, .. systemApps];
        await ReloadFavoritesAsync();
        _loaded = true;
        CountText.Text = $"{systemApps.Count} reale Windows-Anwendungen + {noxViews.Count} Nox-Bereiche indiziert.";
        RenderList();
    }

    private async Task ReloadFavoritesAsync()
    {
        IReadOnlyList<AppFavoriteEntry> favs = await _host.MemoryStore.GetFavoritesAsync();
        _favoriteIds = favs.Select(f => f.AppId).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private void RenderList()
    {
        string query = SearchBox.Text.Trim();
        IEnumerable<InstalledAppEntry> items = _allEntries;

        if (_activeSourceFilter == "Favoriten")
        {
            items = items.Where(a => _favoriteIds.Contains(a.Id));
        }
        else if (!string.IsNullOrEmpty(_activeSourceFilter))
        {
            items = items.Where(a => string.Equals(a.Source, _activeSourceFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            items = items.Where(a =>
                a.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (a.Category?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                a.Source.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        _currentFiltered = items.Take(80).ToList();
        AppsListPanel.Children.Clear();

        if (_currentFiltered.Count == 0)
        {
            AppsListPanel.Children.Add(new TextBlock
            {
                Text = "Keine passenden Anwendungen gefunden.",
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"],
                Margin = new Thickness(4, 12, 0, 0)
            });
            return;
        }

        foreach (InstalledAppEntry app in _currentFiltered)
        {
            bool isFav = _favoriteIds.Contains(app.Id);
            var row = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(145, 22, 25, 33)),
                BorderBrush = (Brush)Application.Current.Resources["NoxRimBorderBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 10, 14, 10)
            };

            var grid = new Grid { ColumnSpacing = 12 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = app.DisplayName,
                FontSize = 14,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"]
            });
            info.Children.Add(new TextBlock
            {
                Text = $"{app.Source} · {app.Category ?? "Anwendung"}",
                FontSize = 11,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
            Grid.SetColumn(info, 0);

            var favBtn = new Button
            {
                Content = isFav ? "★" : "☆",
                Foreground = isFav
                    ? (Brush)Application.Current.Resources["NoxWarningBrush"]
                    : (Brush)Application.Current.Resources["NoxTextMutedBrush"],
                Style = (Style)Application.Current.Resources["NoxPillButtonStyle"],
                Padding = new Thickness(10, 6, 10, 6)
            };
            ToolTipService.SetToolTip(favBtn, isFav ? "Aus Favoriten entfernen" : "Zu Favoriten hinzufügen");
            favBtn.Click += async (_, _) =>
            {
                if (_favoriteIds.Contains(app.Id))
                {
                    await _host.MemoryStore.RemoveFavoriteAsync(app.Id);
                    _favoriteIds.Remove(app.Id);
                }
                else
                {
                    await _host.MemoryStore.SetFavoriteAsync(new AppFavoriteEntry(app.Id, app.DisplayName, app.LaunchTarget, _favoriteIds.Count, DateTimeOffset.UtcNow));
                    _favoriteIds.Add(app.Id);
                }
                RenderList();
            };
            Grid.SetColumn(favBtn, 1);

            var launchBtn = new Button
            {
                Content = app.LaunchTarget.StartsWith("nox://", StringComparison.OrdinalIgnoreCase) ? "Öffnen" : "Starten",
                Style = (Style)Application.Current.Resources["NoxPrimaryButtonStyle"],
                Padding = new Thickness(14, 6, 14, 6)
            };
            launchBtn.Click += async (_, _) => await LaunchEntryAsync(app);
            Grid.SetColumn(launchBtn, 2);

            grid.Children.Add(info);
            grid.Children.Add(favBtn);
            grid.Children.Add(launchBtn);
            row.Child = grid;
            AppsListPanel.Children.Add(row);
        }
    }

    private async Task LaunchEntryAsync(InstalledAppEntry app)
    {
        if (app.LaunchTarget.StartsWith("nox://", StringComparison.OrdinalIgnoreCase))
        {
            string viewName = app.LaunchTarget["nox://".Length..];
            if (Enum.TryParse(viewName, true, out NoxViewKind kind))
            {
                _host.RequestNavigate(kind);
            }
            return;
        }

        if (_host.ProcessLauncher.TryLaunchApp(app, out string err))
        {
            await _host.MemoryStore.RecordLaunchAsync(new AppRecentEntry(app.Id, app.DisplayName, app.LaunchTarget, DateTimeOffset.UtcNow, 1));
            _host.ShowToast($"„{app.DisplayName}“ gestartet.");
        }
        else
        {
            _host.ShowToast(err);
        }
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e) => RenderList();

    private async void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && _currentFiltered.Count > 0)
        {
            await LaunchEntryAsync(_currentFiltered[0]);
        }
    }

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string filter })
        {
            _activeSourceFilter = filter;
            RenderList();
        }
    }

    private async void OnRefreshAppsClick(object sender, RoutedEventArgs e)
    {
        CountText.Text = "Aktualisiere App-Katalog …";
        await EnsureLoadedAsync(force: true);
    }
}
