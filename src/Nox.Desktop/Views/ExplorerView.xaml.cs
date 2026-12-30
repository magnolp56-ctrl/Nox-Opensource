using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Nox.Contracts;
using Nox.Core;
using Nox.Desktop.Services;
using Nox.Platform.Windows;
using Windows.System;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class ExplorerView : UserControl
{
    private sealed class ExplorerTabState(string path)
    {
        public string CurrentPath { get; set; } = path;
        public Stack<string> History { get; } = new();
    }

    private readonly NoxAppHost _host;
    private readonly List<ExplorerTabState> _tabs = [];
    private int _activeTabIndex;
    private List<NoxFileItemInfo> _currentItems = [];
    private NoxFileItemInfo? _selectedItem;
    private string _sortField = "Name";
    private bool _sortAsc = true;
    private bool _gridMode;
    private List<string> _clipboardPaths = [];
    private bool _clipboardIsCut;

    public ExplorerView(NoxAppHost host)
    {
        _host = host;
        InitializeComponent();

        string start = _host.Settings.ExplorerFavorites.FirstOrDefault(Directory.Exists)
            ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _tabs.Add(new ExplorerTabState(start));
        RenderSidebar();
        RenderTabs();
        NavigateTo(start, pushHistory: false);
    }

    public void OpenPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string targetDir = Directory.Exists(path) ? path : Path.GetDirectoryName(path) ?? path;
        if (!Directory.Exists(targetDir)) return;
        NavigateTo(targetDir, pushHistory: true);
    }

    public void Refresh()
    {
        RenderSidebar();
        if (_tabs.Count > 0) LoadDirectory(_tabs[_activeTabIndex].CurrentPath);
    }

    private void RenderTabs()
    {
        TabsPanel.Children.Clear();
        for (int i = 0; i < _tabs.Count; i++)
        {
            int idx = i;
            ExplorerTabState tab = _tabs[i];
            bool active = i == _activeTabIndex;
            string label = Path.GetFileName(tab.CurrentPath.TrimEnd(Path.DirectorySeparatorChar));
            if (string.IsNullOrEmpty(label)) label = tab.CurrentPath;

            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(new FontIcon { Glyph = "\uE8B7", FontSize = 11, Foreground = (Brush)Application.Current.Resources["NoxIceBlueBrush"] });
            row.Children.Add(new TextBlock { Text = label, FontSize = 11, MaxWidth = 120, TextTrimming = TextTrimming.CharacterEllipsis });
            if (_tabs.Count > 1)
            {
                var close = new Button { Content = "×", Padding = new Thickness(4, 0, 4, 0), FontSize = 11, Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0) };
                close.Click += (_, _) =>
                {
                    _tabs.RemoveAt(idx);
                    _activeTabIndex = Math.Clamp(_activeTabIndex, 0, _tabs.Count - 1);
                    RenderTabs();
                    LoadDirectory(_tabs[_activeTabIndex].CurrentPath);
                };
                row.Children.Add(close);
            }

            var btn = new Button
            {
                Content = row,
                Padding = new Thickness(10, 4, 8, 4),
                Style = (Style)Application.Current.Resources[active ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"]
            };
            btn.Click += (_, _) =>
            {
                _activeTabIndex = idx;
                RenderTabs();
                LoadDirectory(_tabs[_activeTabIndex].CurrentPath);
            };
            TabsPanel.Children.Add(btn);
        }
    }

    private void RenderSidebar()
    {
        FavoritesPanel.Children.Clear();
        foreach (string fav in _host.Settings.ExplorerFavorites.Where(Directory.Exists))
        {
            string label = Path.GetFileName(fav.TrimEnd(Path.DirectorySeparatorChar));
            if (string.IsNullOrEmpty(label)) label = fav;
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 5, 8, 5),
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new FontIcon { Glyph = "\uE734", FontSize = 11, Foreground = (Brush)Application.Current.Resources["NoxIceBlueBrush"] },
                        new TextBlock { Text = label, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis }
                    }
                }
            };
            btn.Click += (_, _) => NavigateTo(fav, pushHistory: true);
            FavoritesPanel.Children.Add(btn);
        }

        DrivesPanel.Children.Clear();
        foreach (DriveInfo d in DriveInfo.GetDrives())
        {
            if (!d.IsReady) continue;
            double totalGb = d.TotalSize / (1024.0 * 1024 * 1024);
            double usedPct = totalGb > 0 ? (1.0 - (d.AvailableFreeSpace / (double)d.TotalSize)) * 100.0 : 0;
            var sp = new StackPanel { Spacing = 3 };
            sp.Children.Add(new TextBlock { Text = $"{d.Name} ({(string.IsNullOrWhiteSpace(d.VolumeLabel) ? d.DriveType.ToString() : d.VolumeLabel)})", FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            sp.Children.Add(new ProgressBar { Value = usedPct, Maximum = 100, Height = 4 });
            sp.Children.Add(new TextBlock { Text = $"{d.AvailableFreeSpace / (1024.0 * 1024 * 1024):0.0} GB frei von {totalGb:0.0} GB", FontSize = 9.5, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] });

            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(8, 6, 8, 6),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                BorderThickness = new Thickness(0),
                Content = sp
            };
            string root = d.RootDirectory.FullName;
            btn.Click += (_, _) => NavigateTo(root, pushHistory: true);
            DrivesPanel.Children.Add(btn);
        }
    }

    private void NavigateTo(string path, bool pushHistory)
    {
        if (!Directory.Exists(path))
        {
            StatusText.Text = $"Ordner nicht gefunden: {path}";
            return;
        }

        ExplorerTabState tab = _tabs[_activeTabIndex];
        if (pushHistory && !string.Equals(tab.CurrentPath, path, StringComparison.OrdinalIgnoreCase))
        {
            tab.History.Push(tab.CurrentPath);
        }

        tab.CurrentPath = path;
        AddressBox.Text = path;
        BreadcrumbText.Text = path.Replace('\\', '›');
        RenderTabs();
        LoadDirectory(path);
    }

    private void LoadDirectory(string path)
    {
        try
        {
            _currentItems = NoxFileOperationsService.ListDirectory(path).ToList();
            _selectedItem = null;
            UpdatePreview();
            RenderItems();
        }
        catch (Exception ex)
        {
            _currentItems = [];
            ItemsListPanel.Children.Clear();
            ItemsListPanel.Children.Add(new TextBlock { Text = $"Zugriff nicht möglich: {ex.Message}", FontSize = 12, Foreground = (Brush)Application.Current.Resources["NoxWarningBrush"], TextWrapping = TextWrapping.Wrap });
            StatusText.Text = ex.Message;
        }
    }

    private void RenderItems()
    {
        ItemsListPanel.Children.Clear();
        string filter = FilterBox.Text?.Trim() ?? string.Empty;
        IEnumerable<NoxFileItemInfo> q = _currentItems;
        if (!string.IsNullOrEmpty(filter))
        {
            q = q.Where(i => i.Name.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        q = (_sortField, _sortAsc) switch
        {
            ("Date", true) => q.OrderByDescending(i => i.IsDirectory).ThenBy(i => i.LastModifiedLocal),
            ("Date", false) => q.OrderByDescending(i => i.IsDirectory).ThenByDescending(i => i.LastModifiedLocal),
            ("Size", true) => q.OrderByDescending(i => i.IsDirectory).ThenBy(i => i.SizeBytes),
            ("Size", false) => q.OrderByDescending(i => i.IsDirectory).ThenByDescending(i => i.SizeBytes),
            ("Type", true) => q.OrderByDescending(i => i.IsDirectory).ThenBy(i => i.Extension).ThenBy(i => i.Name),
            ("Type", false) => q.OrderByDescending(i => i.IsDirectory).ThenByDescending(i => i.Extension).ThenBy(i => i.Name),
            (_, false) => q.OrderByDescending(i => i.IsDirectory).ThenByDescending(i => i.Name, StringComparer.OrdinalIgnoreCase),
            _ => q.OrderByDescending(i => i.IsDirectory).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
        };

        List<NoxFileItemInfo> items = q.Take(250).ToList();
        StatusText.Text = $"{items.Count} Element(e) · Ordner: {_currentItems.Count(i => i.IsDirectory)} · Dateien: {_currentItems.Count(i => !i.IsDirectory)}";

        if (_gridMode)
        {
            var grid = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, MaximumRowsOrColumns = 4, ItemWidth = 128, ItemHeight = 84 };
            foreach (NoxFileItemInfo item in items)
            {
                bool sel = _selectedItem?.FullPath == item.FullPath;
                var sp = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(new FontIcon { Glyph = GetIconGlyph(item), FontSize = 24, Foreground = GetIconBrush(item) });
                sp.Children.Add(new TextBlock { Text = item.Name, FontSize = 10.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 112 });
                var btn = CreateItemButton(item, sp, sel, new Thickness(6));
                grid.Children.Add(btn);
            }
            ItemsListPanel.Children.Add(grid);
        }
        else
        {
            foreach (NoxFileItemInfo item in items)
            {
                bool sel = _selectedItem?.FullPath == item.FullPath;
                var row = new Grid { ColumnSpacing = 10 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });

                var ic = new FontIcon { Glyph = GetIconGlyph(item), FontSize = 15, Foreground = GetIconBrush(item) };
                var nm = new TextBlock { Text = item.Name, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                var dt = new TextBlock { Text = item.LastModifiedLocal.ToString("dd.MM.yy HH:mm", System.Globalization.CultureInfo.CurrentCulture), FontSize = 10.5, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"], VerticalAlignment = VerticalAlignment.Center };
                var sz = new TextBlock { Text = item.IsDirectory ? "Ordner" : NoxFileOperationsService.FormatSize(item.SizeBytes), FontSize = 10.5, Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"], HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

                Grid.SetColumn(ic, 0);
                Grid.SetColumn(nm, 1);
                Grid.SetColumn(dt, 2);
                Grid.SetColumn(sz, 3);
                row.Children.Add(ic);
                row.Children.Add(nm);
                row.Children.Add(dt);
                row.Children.Add(sz);
                ItemsListPanel.Children.Add(CreateItemButton(item, row, sel, new Thickness(10, 6, 10, 6)));
            }
        }
    }

    private Button CreateItemButton(NoxFileItemInfo item, UIElement content, bool selected, Thickness padding)
    {
        var btn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = padding,
            CornerRadius = new CornerRadius(10),
            Background = selected ? new SolidColorBrush(Color.FromArgb(62, 118, 184, 255)) : new SolidColorBrush(Colors.Transparent),
            BorderBrush = selected ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"] : new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(1),
            Content = content
        };
        btn.Click += (_, _) =>
        {
            _selectedItem = item;
            UpdatePreview();
            RenderItems();
        };
        btn.DoubleTapped += (_, _) => OpenItem(item);
        return btn;
    }

    private void UpdatePreview()
    {
        PreviewImage.Visibility = Visibility.Collapsed;
        PreviewTextBorder.Visibility = Visibility.Collapsed;

        if (_selectedItem is null)
        {
            PreviewTitleText.Text = "Keine Auswahl";
            PreviewMetaText.Text = "Klicke auf eine Datei für Vorschau & Aktionen, Doppelklick öffnet mit Nox.";
            SelectionActionsPanel.Visibility = Visibility.Collapsed;
            return;
        }

        SelectionActionsPanel.Visibility = Visibility.Visible;
        PreviewTitleText.Text = _selectedItem.Name;
        PreviewMetaText.Text = _selectedItem.IsDirectory
            ? $"Ordner\nGeändert: {_selectedItem.LastModifiedLocal:dd.MM.yyyy HH:mm}\nPfad: {_selectedItem.FullPath}"
            : $"Typ: {(_selectedItem.Extension.Length > 0 ? _selectedItem.Extension : "Datei")}\nGröße: {NoxFileOperationsService.FormatSize(_selectedItem.SizeBytes)}\nGeändert: {_selectedItem.LastModifiedLocal:dd.MM.yyyy HH:mm}";
        ZipBtn.Content = _selectedItem.Extension == ".zip" ? "Entpacken" : "Als ZIP";

        if (!_selectedItem.IsDirectory && _selectedItem.Extension is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp")
        {
            try
            {
                PreviewImage.Source = new BitmapImage(new Uri(_selectedItem.FullPath));
                PreviewImage.Visibility = Visibility.Visible;
            }
            catch { }
        }
        else if (!_selectedItem.IsDirectory && _selectedItem.SizeBytes < 256_000 && _selectedItem.Extension is ".txt" or ".md" or ".json" or ".log" or ".cs" or ".xaml" or ".ps1" or ".xml")
        {
            try
            {
                string text = File.ReadAllText(_selectedItem.FullPath);
                PreviewTextBlock.Text = text.Length > 900 ? text[..900] + "\n…" : text;
                PreviewTextBorder.Visibility = Visibility.Visible;
            }
            catch { }
        }
    }

    private void OpenItem(NoxFileItemInfo item)
    {
        if (item.IsDirectory)
        {
            NavigateTo(item.FullPath, pushHistory: true);
            return;
        }

        NoxRouteDecision decision = NoxAppRouter.RouteInput(item.FullPath, _host.Settings.FileAssociations);
        if (decision.HandledByNox)
        {
            _host.RequestRoute(decision);
        }
        else
        {
            if (!_host.ProcessLauncher.TryRevealPath(item.FullPath, out string err)) _host.ShowToast(err);
            else _host.ShowToast($"Windows-Fallback (im Explorer angezeigt): {item.Name}");
        }
    }

    private static string GetIconGlyph(NoxFileItemInfo i) => i.IsDirectory ? "\uE8B7" : i.Extension switch
    {
        ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" => "\uE91B",
        ".txt" or ".md" or ".log" => "\uE8A5",
        ".zip" => "\uF012",
        ".cs" or ".json" or ".xaml" or ".ps1" => "\uE943",
        ".exe" or ".msi" => "\uE756",
        _ => "\uE7C3"
    };

    private static Brush GetIconBrush(NoxFileItemInfo i) => i.IsDirectory
        ? (Brush)Application.Current.Resources["NoxIceBlueBrush"]
        : i.Extension is ".png" or ".jpg" or ".jpeg" or ".webp"
            ? (Brush)Application.Current.Resources["NoxVioletAccentBrush"]
            : (Brush)Application.Current.Resources["NoxTextSecondaryBrush"];

    private async Task<string?> PromptTextAsync(string title, string placeholder, string defaultValue = "")
    {
        var box = new TextBox { PlaceholderText = placeholder, Text = defaultValue };
        var dlg = new ContentDialog
        {
            Title = title,
            Content = box,
            PrimaryButtonText = "OK",
            CloseButtonText = "Abbrechen",
            XamlRoot = XamlRoot
        };
        return await dlg.ShowAsync() == ContentDialogResult.Primary ? box.Text : null;
    }

    private void OnNewTabClick(object sender, RoutedEventArgs e)
    {
        string path = _tabs[_activeTabIndex].CurrentPath;
        _tabs.Add(new ExplorerTabState(path));
        _activeTabIndex = _tabs.Count - 1;
        RenderTabs();
        LoadDirectory(path);
    }

    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        ExplorerTabState tab = _tabs[_activeTabIndex];
        if (tab.History.Count == 0) return;
        string prev = tab.History.Pop();
        NavigateTo(prev, pushHistory: false);
    }

    private void OnUpClick(object sender, RoutedEventArgs e)
    {
        string? parent = Directory.GetParent(_tabs[_activeTabIndex].CurrentPath)?.FullName;
        if (parent is not null) NavigateTo(parent, pushHistory: true);
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e) => LoadDirectory(_tabs[_activeTabIndex].CurrentPath);

    private void OnAddressKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) NavigateTo(AddressBox.Text.Trim(), pushHistory: true);
    }

    private void OnFilterChanged(object sender, TextChangedEventArgs e) => RenderItems();

    private void OnSortClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag })
        {
            if (_sortField == tag) _sortAsc = !_sortAsc;
            else { _sortField = tag; _sortAsc = true; }
            RenderItems();
        }
    }

    private void OnToggleViewModeClick(object sender, RoutedEventArgs e)
    {
        _gridMode = !_gridMode;
        ViewModeBtn.Content = _gridMode ? "Liste" : "Raster";
        RenderItems();
    }

    private async void OnToggleFavoriteClick(object sender, RoutedEventArgs e)
    {
        string cur = _tabs[_activeTabIndex].CurrentPath;
        List<string> favs = _host.Settings.ExplorerFavorites.ToList();
        if (favs.Contains(cur, StringComparer.OrdinalIgnoreCase))
            favs.RemoveAll(f => string.Equals(f, cur, StringComparison.OrdinalIgnoreCase));
        else
            favs.Add(cur);
        await _host.UpdateSettingsAsync(_host.Settings with { ExplorerFavorites = favs });
        RenderSidebar();
    }

    private async void OnNewFolderClick(object sender, RoutedEventArgs e)
    {
        string? name = await PromptTextAsync("Neuer Ordner", "Ordnername", "Neuer Ordner");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            NoxFileOperationsService.CreateFolder(_tabs[_activeTabIndex].CurrentPath, name);
            LoadDirectory(_tabs[_activeTabIndex].CurrentPath);
        }
        catch (Exception ex) { _host.ShowToast(ex.Message); }
    }

    private async void OnNewFileClick(object sender, RoutedEventArgs e)
    {
        string? name = await PromptTextAsync("Neue Textdatei", "Dateiname", "notiz.txt");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            NoxFileOperationsService.CreateTextFile(_tabs[_activeTabIndex].CurrentPath, name);
            LoadDirectory(_tabs[_activeTabIndex].CurrentPath);
        }
        catch (Exception ex) { _host.ShowToast(ex.Message); }
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is null) return;
        _clipboardPaths = [_selectedItem.FullPath];
        _clipboardIsCut = false;
        PasteBtn.IsEnabled = true;
        ClipboardText.Text = $"Kopiert: {_selectedItem.Name}";
    }

    private void OnCutClick(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is null) return;
        _clipboardPaths = [_selectedItem.FullPath];
        _clipboardIsCut = true;
        PasteBtn.IsEnabled = true;
        ClipboardText.Text = $"Ausgeschnitten: {_selectedItem.Name}";
    }

    private async void OnPasteClick(object sender, RoutedEventArgs e)
    {
        if (_clipboardPaths.Count == 0) return;
        string dest = _tabs[_activeTabIndex].CurrentPath;
        bool cut = _clipboardIsCut;
        List<string> src = _clipboardPaths.ToList();
        NoxOperationResult res = await Task.Run(() => NoxFileOperationsService.CopyOrMove(src, dest, cut, NoxFileConflictPolicy.RenameCopy));
        _host.ShowToast(res.Message);
        if (cut && res.Success) { _clipboardPaths.Clear(); PasteBtn.IsEnabled = false; ClipboardText.Text = ""; }
        LoadDirectory(dest);
    }

    private async void OnRenameClick(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is null) return;
        string? next = await PromptTextAsync("Umbenennen", "Neuer Name", _selectedItem.Name);
        if (string.IsNullOrWhiteSpace(next)) return;
        try
        {
            NoxFileOperationsService.Rename(_selectedItem.FullPath, next);
            LoadDirectory(_tabs[_activeTabIndex].CurrentPath);
        }
        catch (Exception ex) { _host.ShowToast(ex.Message); }
    }

    private async void OnZipActionClick(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is null) return;
        NoxFileItemInfo sel = _selectedItem;
        string cur = _tabs[_activeTabIndex].CurrentPath;
        try
        {
            if (sel.Extension == ".zip")
            {
                string outDir = await Task.Run(() => NoxFileOperationsService.ExtractZipArchive(sel.FullPath, cur));
                _host.ShowToast($"Entpackt nach: {Path.GetFileName(outDir)}");
            }
            else
            {
                string zipPath = Path.Combine(cur, $"{Path.GetFileNameWithoutExtension(sel.Name)}.zip");
                string created = await Task.Run(() => NoxFileOperationsService.CreateZipArchive((string[])[sel.FullPath], zipPath));
                _host.ShowToast($"ZIP erstellt: {Path.GetFileName(created)}");
            }
            LoadDirectory(cur);
        }
        catch (Exception ex) { _host.ShowToast(ex.Message); }
    }

    private async void OnDeleteRecycleClick(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is null) return;
        var dlg = new ContentDialog
        {
            Title = "In Papierkorb verschieben?",
            Content = $"„{_selectedItem.Name}“ wird sicher in den Windows-Papierkorb verschoben.",
            PrimaryButtonText = "In Papierkorb",
            CloseButtonText = "Abbrechen",
            XamlRoot = XamlRoot
        };
        if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;
        if (WindowsRecycleBinService.TryMoveToRecycleBin((string[])[_selectedItem.FullPath], out string err))
        {
            _host.ShowToast("In Papierkorb verschoben.");
            LoadDirectory(_tabs[_activeTabIndex].CurrentPath);
        }
        else
        {
            _host.ShowToast(err);
        }
    }

    private void OnOpenSelectedClick(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is not null) OpenItem(_selectedItem);
    }

    private void OnRevealWindowsFallbackClick(object sender, RoutedEventArgs e)
    {
        string target = _selectedItem?.FullPath ?? _tabs[_activeTabIndex].CurrentPath;
        if (!_host.ProcessLauncher.TryRevealPath(target, out string err)) _host.ShowToast(err);
    }

    private void OnKeyCopy(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OnCopyClick(sender, new RoutedEventArgs()); args.Handled = true; }
    private void OnKeyCut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OnCutClick(sender, new RoutedEventArgs()); args.Handled = true; }
    private void OnKeyPaste(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OnPasteClick(sender, new RoutedEventArgs()); args.Handled = true; }
    private void OnKeyFocusFilter(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { FilterBox.Focus(FocusState.Programmatic); args.Handled = true; }
    private void OnKeyRename(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OnRenameClick(sender, new RoutedEventArgs()); args.Handled = true; }
    private void OnKeyRefresh(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OnRefreshClick(sender, new RoutedEventArgs()); args.Handled = true; }
    private void OnKeyBack(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OnBackClick(sender, new RoutedEventArgs()); args.Handled = true; }
    private void OnKeyUp(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OnUpClick(sender, new RoutedEventArgs()); args.Handled = true; }
    private void OnKeyDelete(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OnDeleteRecycleClick(sender, new RoutedEventArgs()); args.Handled = true; }
}
