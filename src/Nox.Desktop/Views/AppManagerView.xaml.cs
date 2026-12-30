using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts.Platform;
using Nox.Core;
using Nox.Design;
using Nox.Desktop.Services;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class AppManagerView : UserControl
{
    private readonly NoxAppHost _host;
    private List<InstalledAppEntry> _installed = [];

    public AppManagerView(NoxAppHost host)
    {
        _host = host;
        InitializeComponent();
        Loaded += async (_, _) => await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        IReadOnlyList<InstalledAppEntry> apps = await _host.AppCatalog.GetInstalledAppsAsync(false);
        _installed = apps.OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
        Render();
    }

    private void Render()
    {
        string q = SearchBox.Text?.Trim() ?? string.Empty;
        List<NoxAppDescriptor> noxApps = NoxMaterialSystem.DefaultApps
            .Where(a => string.IsNullOrEmpty(q) || a.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();
        List<InstalledAppEntry> winApps = _installed
            .Where(a => string.IsNullOrEmpty(q) || a.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();

        SummaryText.Text = $"{noxApps.Count} Nox-Apps · {winApps.Count} erkannte Windows-Programme · Autostart: {(_host.AutostartService.IsEnabled() ? "Aktiv" : "Deaktiviert")}";

        NoxAppsPanel.Children.Clear();
        foreach (NoxAppDescriptor a in noxApps)
        {
            var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(10, 7, 10, 7) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid icon = NoxIconFactory.CreateAppSquircle(a, 30, showSpecular: false);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock { Text = a.DisplayName, FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            info.Children.Add(new TextBlock { Text = $"Nox Native · ID: {a.AppId}", FontSize = 10, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] });

            var openBtn = new Button { Content = "Öffnen", Padding = new Thickness(12, 4, 12, 4), FontSize = 11, Style = (Style)Application.Current.Resources["NoxPrimaryButtonStyle"] };
            openBtn.Click += (_, _) => _host.RequestRoute(new NoxRouteDecision(true, a.AppId, null, false, "App-Manager"));

            Grid.SetColumn(icon, 0);
            Grid.SetColumn(info, 1);
            Grid.SetColumn(openBtn, 2);
            row.Children.Add(icon); row.Children.Add(info); row.Children.Add(openBtn);
            NoxAppsPanel.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromArgb(46, 20, 26, 40)), Child = row });
        }

        WindowsAppsPanel.Children.Clear();
        foreach (InstalledAppEntry w in winApps.Take(120))
        {
            var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(10, 6, 10, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = w.DisplayName, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(new TextBlock { Text = $"{w.Source} · {w.LaunchTarget}", FontSize = 9.5, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"], TextTrimming = TextTrimming.CharacterEllipsis });

            var launchBtn = new Button { Content = "Starten", Padding = new Thickness(10, 3, 10, 3), FontSize = 10.5, Style = (Style)Application.Current.Resources["NoxPillButtonStyle"] };
            launchBtn.Click += (_, _) =>
            {
                if (!_host.ProcessLauncher.TryLaunchApp(w, out string err)) _host.ShowToast(err);
            };
            Grid.SetColumn(info, 0);
            Grid.SetColumn(launchBtn, 1);
            row.Children.Add(info); row.Children.Add(launchBtn);
            WindowsAppsPanel.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)), Child = row });
        }
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => Render();
    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await RefreshAsync();
    private void OnOpenWindowsAppsFallbackClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:appsfeatures", out _);
}
