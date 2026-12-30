using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;
using Nox.Browser;
using Nox.Contracts;
using Nox.Contracts.Sdk;
using Nox.Desktop.Services;
using Nox.Security;
using Windows.System;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class BrowserView : UserControl
{
    private sealed class TabState
    {
        public required string Id { get; init; }
        public required bool IsPrivate { get; init; }
        public required string Workspace { get; init; }
        public required WebView2 Control { get; init; }
        public string Title { get; set; } = "Nox Startseite";
        public string Url { get; set; } = "about:blank";
        public bool Initialized { get; set; }
        public bool IsPinned { get; set; }
        public bool HasActiveDownload { get; set; }
        public bool IsSleeping { get; set; }
    }

    private readonly NoxAppHost _host;
    private readonly List<TabState> _tabs = [];
    private TabState? _activeTab;
    private string _activeWorkspace = "Personal";
    private bool _loadingUi = true;
    private bool _verticalTabs;
    private bool _splitEnabled;
    private bool _splitInitialized;
    private double _zoomFactor = 1.0;

    public BrowserView(NoxAppHost host)
    {
        _host = host;
        InitializeComponent();

        _activeWorkspace = _host.Settings.BrowserActiveWorkspace.ToString();
        _verticalTabs = _host.Settings.BrowserVerticalTabs;
        JsToggle.IsOn = _host.Settings.BrowserEnableJavaScript;
        PopupToggle.IsOn = _host.Settings.BrowserBlockPopups;
        TrackToggle.IsOn = _host.Settings.BrowserTrackingProtection;
        SleepToggle.IsOn = _host.Settings.BrowserAutoSleepTabs;
        SelectWorkspaceCombo(_activeWorkspace);
        ApplyVerticalTabsLayout();
        _loadingUi = false;

        RenderBookmarks();
        RenderDownloads();
    }

    public async Task EnsureInitializedAsync()
    {
        if (_tabs.Count == 0)
        {
            await OpenNewTabAsync("nox://start", _host.Settings.BrowserPrivateModeDefault);
        }
    }

    private void SelectWorkspaceCombo(string ws)
    {
        foreach (object item in WorkspaceCombo.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), ws, StringComparison.OrdinalIgnoreCase))
            {
                WorkspaceCombo.SelectedItem = cbi;
                return;
            }
        }
        if (WorkspaceCombo.Items.Count > 0) WorkspaceCombo.SelectedIndex = 0;
    }

    private async Task OpenNewTabAsync(string initialUrl, bool isPrivate)
    {
        var webView = new WebView2
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Visibility = Visibility.Collapsed
        };

        var tab = new TabState
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            IsPrivate = isPrivate,
            Workspace = _activeWorkspace,
            Control = webView,
            Title = isPrivate ? "Privat-Tab" : "Nox Startseite",
            Url = initialUrl
        };

        _tabs.Add(tab);
        WebViewHostGrid.Children.Add(webView);
        SelectTab(tab);

        try
        {
            string profileDir = Path.Combine(_host.Paths.DataDirectory, isPrivate ? "webview2-private" : "webview2-profile");
            Directory.CreateDirectory(profileDir);

            CoreWebView2Environment env = await CoreWebView2Environment.CreateWithOptionsAsync(null, profileDir, new CoreWebView2EnvironmentOptions());
            CoreWebView2ControllerOptions ctrlOptions = env.CreateCoreWebView2ControllerOptions();
            if (isPrivate) ctrlOptions.IsInPrivateModeEnabled = true;

            await webView.EnsureCoreWebView2Async(env, ctrlOptions);
            CoreWebView2 core = webView.CoreWebView2;

            // Strikte Sicherheitsgrenzen: Sandbox aktiv, keine Host-Objekte, keine WebMessage-Bridge!
            core.Settings.IsScriptEnabled = _host.Settings.BrowserEnableJavaScript;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = true;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsBuiltInErrorPageEnabled = true;

            core.NavigationStarting += (_, args) =>
            {
                if (args.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase) || args.Uri == "about:blank") return;
                if (!InputValidator.IsSafeExternalWebUri(args.Uri))
                {
                    args.Cancel = true;
                    BrowserStatusText.Text = $"Blockiertes URL-Schema: {args.Uri}";
                    return;
                }

                if (_host.Settings.BrowserTrackingProtection)
                {
                    string stripped = BrowserSessionManager.StripTrackingParameters(args.Uri);
                    if (!string.Equals(stripped, args.Uri, StringComparison.Ordinal))
                    {
                        args.Cancel = true;
                        core.Navigate(stripped);
                        return;
                    }
                }

                if (tab == _activeTab)
                {
                    AddressBox.Text = args.Uri;
                    BrowserStatusText.Text = $"Lade {args.Uri} …";
                }
            };

            core.NavigationCompleted += (_, args) =>
            {
                string? src = core.Source;
                bool isSyntheticPage = string.IsNullOrEmpty(src)
                    || src.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(src, "about:blank", StringComparison.OrdinalIgnoreCase);

                if (!isSyntheticPage)
                {
                    tab.Url = src!;
                    tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? tab.Url : core.DocumentTitle;
                    _host.BrowserSessions.RecordHistory(tab.Url, tab.IsPrivate);
                }

                if (tab == _activeTab)
                {
                    AddressBox.Text = (tab.Url.StartsWith("nox://", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(tab.Url, "about:blank", StringComparison.OrdinalIgnoreCase)) ? "" : tab.Url;
                    BackBtn.IsEnabled = core.CanGoBack;
                    ForwardBtn.IsEnabled = core.CanGoForward;
                    BrowserStatusText.Text = args.IsSuccess ? $"Fertig: {tab.Title}" : $"Ladefehler ({args.WebErrorStatus})";
                    SecurityBadgeText.Text = tab.IsPrivate
                        ? "Privat · KI gesperrt"
                        : tab.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                            ? "HTTPS · Isoliert"
                            : "Lokal / Isoliert";
                }
                RenderTabs();
            };

            core.DocumentTitleChanged += (_, _) =>
            {
                tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? tab.Url : core.DocumentTitle;
                RenderTabs();
            };

            core.NewWindowRequested += async (_, args) =>
            {
                args.Handled = true;
                if (_host.Settings.BrowserBlockPopups && !args.IsUserInitiated)
                {
                    BrowserStatusText.Text = "Unerwünschtes Popup blockiert.";
                    return;
                }
                if (InputValidator.IsSafeExternalWebUri(args.Uri))
                {
                    await OpenNewTabAsync(args.Uri, tab.IsPrivate);
                }
            };

            core.PermissionRequested += (_, args) =>
            {
                args.State = CoreWebView2PermissionState.Deny;
                BrowserStatusText.Text = $"Berechtigung ‚{args.PermissionKind}‘ blockiert (Standardrichtlinie).";
            };

            core.DownloadStarting += (_, args) =>
            {
                var op = args.DownloadOperation;
                tab.HasActiveDownload = true;
                string id = Guid.NewGuid().ToString("N")[..8];
                string fileName = Path.GetFileName(args.ResultFilePath);
                _host.BrowserSessions.UpsertDownload(new BrowserDownloadRecord(id, fileName, args.ResultFilePath, 0, op.TotalBytesToReceive > 0 ? op.TotalBytesToReceive : null, "Läuft", DateTimeOffset.UtcNow));
                DispatcherQueue.TryEnqueue(RenderDownloads);

                op.StateChanged += (_, _) =>
                {
                    if (op.State is CoreWebView2DownloadState.Completed or CoreWebView2DownloadState.Interrupted)
                    {
                        tab.HasActiveDownload = false;
                    }
                    _host.BrowserSessions.UpsertDownload(new BrowserDownloadRecord(id, fileName, args.ResultFilePath, op.BytesReceived, op.TotalBytesToReceive > 0 ? op.TotalBytesToReceive : null, op.State.ToString(), DateTimeOffset.UtcNow));
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        RenderDownloads();
                        if (op.State == CoreWebView2DownloadState.Completed) _host.ShowToast($"Download fertig: {fileName}");
                    });
                };
            };

            tab.Initialized = true;
            NavigateTab(tab, initialUrl);
        }
        catch (Exception ex)
        {
            BrowserStatusText.Text = $"WebView2 Startfehler: {ex.Message}";
            _host.ShowToast("WebView2 konnte nicht gestartet werden.");
        }
    }

    private async void SelectTab(TabState tab)
    {
        if (_activeTab is not null && _activeTab != tab && _host.Settings.BrowserAutoSleepTabs && !_activeTab.IsPinned && !_activeTab.HasActiveDownload && _activeTab.Initialized && _activeTab.Control.CoreWebView2 is not null)
        {
            try
            {
                _activeTab.Control.Visibility = Visibility.Collapsed;
                _activeTab.IsSleeping = await _activeTab.Control.CoreWebView2.TrySuspendAsync();
            }
            catch { }
        }

        _activeTab = tab;
        foreach (TabState t in _tabs)
        {
            t.Control.Visibility = t == tab ? Visibility.Visible : Visibility.Collapsed;
        }
        if (tab.IsSleeping && tab.Control.CoreWebView2 is not null)
        {
            try { tab.Control.CoreWebView2.Resume(); tab.IsSleeping = false; } catch { }
        }

        AddressBox.Text = (tab.Url.StartsWith("nox://", StringComparison.OrdinalIgnoreCase)
            || string.Equals(tab.Url, "about:blank", StringComparison.OrdinalIgnoreCase)) ? "" : tab.Url;
        BackBtn.IsEnabled = tab.Initialized && tab.Control.CoreWebView2?.CanGoBack == true;
        ForwardBtn.IsEnabled = tab.Initialized && tab.Control.CoreWebView2?.CanGoForward == true;
        RenderTabs();
    }

    private void CloseTab(TabState tab)
    {
        _host.BrowserSessions.RecordClosedTab(tab.Workspace, tab.Title, tab.Url, tab.IsPrivate);
        if (_tabs.Count <= 1)
        {
            NavigateTab(tab, "nox://start");
            return;
        }

        int idx = _tabs.IndexOf(tab);
        _tabs.Remove(tab);
        WebViewHostGrid.Children.Remove(tab.Control);
        try { tab.Control.Close(); } catch { }
        if (_activeTab == tab) SelectTab(_tabs[Math.Clamp(idx - 1, 0, _tabs.Count - 1)]);
        else RenderTabs();
    }

    private void NavigateTab(TabState tab, string rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput) || string.Equals(rawInput.Trim(), "nox://start", StringComparison.OrdinalIgnoreCase))
        {
            tab.Url = "nox://start";
            tab.Title = "Nox Startseite";
            if (tab.Initialized && tab.Control.CoreWebView2 is not null)
            {
                tab.Control.CoreWebView2.NavigateToString(BrowserSessionManager.BuildOfflineStartPageHtml(_host.Settings.BrowserBookmarks));
            }
            if (tab == _activeTab) AddressBox.Text = "";
            RenderTabs();
            return;
        }

        if (!_host.BrowserSessions.TryResolveAddress(rawInput, _host.Settings.BrowserSearchEngine, out Uri? uri, out string err))
        {
            BrowserStatusText.Text = err;
            _host.ShowToast(err);
            return;
        }

        string target = _host.Settings.BrowserTrackingProtection
            ? BrowserSessionManager.StripTrackingParameters(uri!.AbsoluteUri)
            : uri!.AbsoluteUri;
        tab.Url = target;
        if (tab == _activeTab) AddressBox.Text = target;
        if (tab.Initialized && tab.Control.CoreWebView2 is not null) tab.Control.CoreWebView2.Navigate(target);
    }

    private void ApplyVerticalTabsLayout()
    {
        VerticalTabsColumn.Width = _verticalTabs ? new GridLength(195) : new GridLength(0);
        VerticalTabsSidebar.Visibility = _verticalTabs ? Visibility.Visible : Visibility.Collapsed;
        TabsBarPanel.Visibility = _verticalTabs ? Visibility.Collapsed : Visibility.Visible;
        VertTabsBtn.Content = _verticalTabs ? "Horizontal" : "Vertikal";
    }

    private void RenderTabs()
    {
        TabsBarPanel.Children.Clear();
        VerticalTabsPanel.Children.Clear();

        List<TabState> wsTabs = _tabs.Where(t => string.Equals(t.Workspace, _activeWorkspace, StringComparison.OrdinalIgnoreCase)).ToList();
        if (wsTabs.Count == 0) wsTabs = _tabs;

        foreach (TabState tab in wsTabs.OrderByDescending(t => t.IsPinned))
        {
            bool active = tab == _activeTab;
            string prefix = (tab.IsPinned ? "• " : "") + (tab.IsPrivate ? "Privat · " : "") + (tab.IsSleeping ? "zZ " : "");
            string shortTitle = tab.Title.Length > 20 ? tab.Title[..20] + "…" : tab.Title;

            var pill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 4, 5, 4),
                Background = active ? new SolidColorBrush(Color.FromArgb(72, 139, 117, 255)) : new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
                BorderBrush = active ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"] : new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
            var selectBtn = new Button
            {
                Content = prefix + shortTitle,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2, 0, 2, 0),
                FontSize = 11.5,
                Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"]
            };
            selectBtn.Click += (_, _) => SelectTab(tab);

            var closeBtn = new Button
            {
                Content = "×",
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 0, 4, 0),
                FontSize = 11.5,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            };
            closeBtn.Click += (_, _) => CloseTab(tab);

            row.Children.Add(selectBtn);
            row.Children.Add(closeBtn);
            pill.Child = row;
            if (_verticalTabs) VerticalTabsPanel.Children.Add(pill);
            else TabsBarPanel.Children.Add(pill);
        }
    }

    private void RenderBookmarks()
    {
        BookmarksBarPanel.Children.Clear();
        foreach (BrowserBookmark bm in _host.Settings.BrowserBookmarks)
        {
            var btn = new Button
            {
                Content = bm.Title,
                FontSize = 11,
                Padding = new Thickness(10, 4, 10, 4),
                Style = (Style)Application.Current.Resources["NoxPillButtonStyle"]
            };
            ToolTipService.SetToolTip(btn, bm.Url);
            btn.Click += (_, _) => { if (_activeTab is not null) NavigateTab(_activeTab, bm.Url); };
            BookmarksBarPanel.Children.Add(btn);
        }
    }

    private void RenderDownloads()
    {
        DownloadsListPanel.Children.Clear();
        if (_host.BrowserSessions.Downloads.Count == 0)
        {
            DownloadsListPanel.Children.Add(new TextBlock { Text = "Keine Downloads in dieser Sitzung.", FontSize = 11.5, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] });
            return;
        }
        foreach (BrowserDownloadRecord dl in _host.BrowserSessions.Downloads)
        {
            string progress = dl.TotalBytes is > 0 ? $"{dl.BytesReceived / 1024} / {dl.TotalBytes.Value / 1024} KB" : $"{dl.BytesReceived / 1024} KB";
            DownloadsListPanel.Children.Add(new TextBlock { Text = $"{dl.FileName} — {dl.State} ({progress})", FontSize = 11.5, Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"] });
        }
    }

    private async void OnWorkspaceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi || WorkspaceCombo.SelectedItem is not ComboBoxItem { Tag: string ws }) return;
        _activeWorkspace = ws;
        if (Enum.TryParse(ws, out NoxBrowserWorkspace parsed))
        {
            await _host.UpdateSettingsAsync(_host.Settings with { BrowserActiveWorkspace = parsed });
        }
        TabState? matching = _tabs.FirstOrDefault(t => string.Equals(t.Workspace, ws, StringComparison.OrdinalIgnoreCase));
        if (matching is not null) SelectTab(matching);
        else await OpenNewTabAsync("nox://start", isPrivate: false);
    }

    private async void OnNewTabClick(object sender, RoutedEventArgs e) => await OpenNewTabAsync("nox://start", isPrivate: false);
    private async void OnNewPrivateTabClick(object sender, RoutedEventArgs e) => await OpenNewTabAsync("nox://start", isPrivate: true);
    private async void OnReopenClosedTabClick(object sender, RoutedEventArgs e)
    {
        var popped = _host.BrowserSessions.PopClosedTab();
        if (popped is null) { _host.ShowToast("Kein geschlossener Tab vorhanden."); return; }
        await OpenNewTabAsync(popped.Value.Url, isPrivate: false);
    }

    private async void OnToggleVerticalTabsClick(object sender, RoutedEventArgs e)
    {
        _verticalTabs = !_verticalTabs;
        ApplyVerticalTabsLayout();
        RenderTabs();
        await _host.UpdateSettingsAsync(_host.Settings with { BrowserVerticalTabs = _verticalTabs });
    }

    private async void OnToggleSplitViewClick(object sender, RoutedEventArgs e)
    {
        _splitEnabled = !_splitEnabled;
        SplitColumn.Width = _splitEnabled ? new GridLength(0.85, GridUnitType.Star) : new GridLength(0);
        SplitPaneBorder.Visibility = _splitEnabled ? Visibility.Visible : Visibility.Collapsed;
        SplitViewBtn.Style = (Style)Application.Current.Resources[_splitEnabled ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];

        if (_splitEnabled && !_splitInitialized)
        {
            try
            {
                await SplitWebView.EnsureCoreWebView2Async();
                SplitWebView.CoreWebView2.Settings.AreHostObjectsAllowed = false;
                SplitWebView.CoreWebView2.Settings.IsWebMessageEnabled = false;
                SplitWebView.CoreWebView2.NavigateToString(BrowserSessionManager.BuildOfflineStartPageHtml(_host.Settings.BrowserBookmarks));
                _splitInitialized = true;
            }
            catch (Exception ex) { _host.ShowToast($"Split View Fehler: {ex.Message}"); }
        }
    }

    private void OnSplitAddressKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || !_splitInitialized) return;
        if (_host.BrowserSessions.TryResolveAddress(SplitAddressBox.Text, _host.Settings.BrowserSearchEngine, out Uri? uri, out string err))
            SplitWebView.CoreWebView2.Navigate(uri!.AbsoluteUri);
        else _host.ShowToast(err);
    }

    private async void OnToggleReadingModeClick(object sender, RoutedEventArgs e)
    {
        bool show = ReaderDrawer.Visibility != Visibility.Visible;
        ReaderDrawer.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ReaderColumn.Width = show ? new GridLength(320) : new GridLength(0);
        if (!show || _activeTab?.Control.CoreWebView2 is null) return;
        try
        {
            string rawJson = await _activeTab.Control.CoreWebView2.ExecuteScriptAsync("document.body ? document.body.innerText.slice(0, 8000) : ''");
            ReaderTextBlock.Text = JsonSerializer.Deserialize<string>(rawJson) ?? "Kein Text extrahierbar.";
        }
        catch { ReaderTextBlock.Text = "Lese-Modus auf dieser Seite nicht verfügbar."; }
    }

    private void OnBackClick(object sender, RoutedEventArgs e) { if (_activeTab?.Control.CoreWebView2?.CanGoBack == true) _activeTab.Control.CoreWebView2.GoBack(); }
    private void OnForwardClick(object sender, RoutedEventArgs e) { if (_activeTab?.Control.CoreWebView2?.CanGoForward == true) _activeTab.Control.CoreWebView2.GoForward(); }
    private void OnReloadClick(object sender, RoutedEventArgs e) { _activeTab?.Control.CoreWebView2?.Reload(); }
    private void OnHomeClick(object sender, RoutedEventArgs e) { if (_activeTab is not null) NavigateTab(_activeTab, "nox://start"); }
    private void OnAddressKeyDown(object sender, KeyRoutedEventArgs e) { if (e.Key == VirtualKey.Enter && _activeTab is not null) NavigateTab(_activeTab, AddressBox.Text); }
    private void OnZoomOutClick(object sender, RoutedEventArgs e) => SetZoom(_zoomFactor - 0.1);
    private void OnZoomInClick(object sender, RoutedEventArgs e) => SetZoom(_zoomFactor + 0.1);

    private async void SetZoom(double val)
    {
        _zoomFactor = Math.Clamp(val, 0.5, 2.0);
        ZoomText.Text = $"{_zoomFactor * 100:0}%";
        string script = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"if(document.body)document.body.style.zoom='{_zoomFactor:0.00}';");
        foreach (TabState t in _tabs)
        {
            if (t.Initialized && t.Control.CoreWebView2 is not null)
            {
                try { await t.Control.CoreWebView2.ExecuteScriptAsync(script); } catch { }
            }
        }
    }

    private async void OnAddBookmarkClick(object sender, RoutedEventArgs e)
    {
        if (_activeTab is null || !InputValidator.IsSafeExternalWebUri(_activeTab.Url)) return;
        List<BrowserBookmark> next = [.. _host.Settings.BrowserBookmarks];
        if (next.Any(b => string.Equals(b.Url, _activeTab.Url, StringComparison.OrdinalIgnoreCase))) { _host.ShowToast("Lesezeichen existiert bereits."); return; }
        next.Add(BrowserSessionManager.CreateBookmark(_activeTab.Title, _activeTab.Url));
        await _host.UpdateSettingsAsync(_host.Settings with { BrowserBookmarks = next });
        RenderBookmarks();
        _host.ShowToast("Lesezeichen gespeichert.");
    }

    private void OnToggleDownloadsClick(object sender, RoutedEventArgs e) => DownloadsDrawer.Visibility = DownloadsDrawer.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    private void OnToggleOptionsClick(object sender, RoutedEventArgs e) => OptionsDrawer.Visibility = OptionsDrawer.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private async void OnBrowserSettingToggled(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        bool js = JsToggle.IsOn;
        foreach (TabState tab in _tabs) { if (tab.Initialized && tab.Control.CoreWebView2 is not null) tab.Control.CoreWebView2.Settings.IsScriptEnabled = js; }
        await _host.UpdateSettingsAsync(_host.Settings with
        {
            BrowserEnableJavaScript = js,
            BrowserBlockPopups = PopupToggle.IsOn,
            BrowserTrackingProtection = TrackToggle.IsOn,
            BrowserAutoSleepTabs = SleepToggle.IsOn
        });
    }

    private void OnSaveToNotesClick(object sender, RoutedEventArgs e)
    {
        if (_activeTab is null) return;
        string notesDir = Path.Combine(_host.Paths.DataDirectory, "notes");
        Directory.CreateDirectory(notesDir);
        string file = Path.Combine(notesDir, $"Browser-{DateTime.Now:yyyyMMdd-HHmmss}.md");
        File.WriteAllText(file, $"# {_activeTab.Title}\n\nQuelle: {_activeTab.Url}\n\n");
        _host.ShowToast("Link in Nox Notes gespeichert.");
    }

    private async void OnClearDataClick(object sender, RoutedEventArgs e)
    {
        _host.BrowserSessions.ClearHistory();
        if (_activeTab?.Control.CoreWebView2?.Profile is not null)
        {
            try { await _activeTab.Control.CoreWebView2.Profile.ClearBrowsingDataAsync(); } catch { }
        }
        _host.ShowToast("Verlauf & Browserdaten geleert.");
    }

    private async void OnSummarizeWithAiClick(object sender, RoutedEventArgs e)
    {
        if (_activeTab?.Control.CoreWebView2 is null) return;
        if (!BrowserSessionManager.CanCaptureForAi(_activeTab.IsPrivate))
        {
            _host.ShowToast("Datenschutz: Private Tabs sind automatisch von KI-Kontexterfassung ausgeschlossen.");
            return;
        }
        try
        {
            string rawJson = await _activeTab.Control.CoreWebView2.ExecuteScriptAsync("document.body ? document.body.innerText.slice(0, 4000) : ''");
            string excerpt = JsonSerializer.Deserialize<string>(rawJson) ?? string.Empty;
            string wrappedPrompt = BrowserSessionManager.PrepareUntrustedPageSummaryPrompt(_activeTab.Title, _activeTab.Url, excerpt);
            _host.RequestQuickPrompt(wrappedPrompt, isUntrustedOrigin: true, untrustedSourceLabel: _activeTab.Url);
        }
        catch (Exception ex) { _host.ShowToast($"Seiteninhalt nicht lesbar: {ex.Message}"); }
    }

    private async void OnNewTabShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { await OpenNewTabAsync("nox://start", false); args.Handled = true; }
    private async void OnReopenTabShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OnReopenClosedTabClick(sender, new RoutedEventArgs()); await Task.CompletedTask; args.Handled = true; }
    private void OnFocusAddressShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { AddressBox.Focus(FocusState.Programmatic); AddressBox.SelectAll(); args.Handled = true; }
}
