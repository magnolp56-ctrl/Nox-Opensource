using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Nox.Contracts;
using Nox.Contracts.Events;
using Nox.Contracts.Platform;
using Nox.Contracts.Sdk;
using Nox.Core;
using Nox.Design;
using Nox.Desktop.Controls;
using Nox.Desktop.Services;
using Nox.Desktop.Views;
using Nox.Gaming;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace Nox.Desktop;

public sealed partial class MainWindow : Window
{
    private sealed record SearchResultItem(string Group, string Title, string Subtitle, string Glyph, Action Execute);

    private readonly NoxAppHost _host;
    private readonly NoxGlassController _glassController;
    private readonly AppWindow _appWindow;
    private readonly DispatcherTimer _statusTimer;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _saveBoundsTimer;

    private readonly Dictionary<string, NoxFloatingWindow> _openWindows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, UIElement> _viewCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Button> _dockButtons = new(StringComparer.OrdinalIgnoreCase);

    private List<InstalledAppEntry> _cachedInstalledApps = [];
    private List<SearchResultItem> _currentSearchResults = [];
    private int _selectedSearchIndex = -1;
    private GameProfile? _pendingDetectedGame;
    private bool _exitingCleanly;
    private bool _suppressCcSlider = true;
    private bool _suppressModeToggles = true;
    private bool _dockAutoHidden;
    private bool _startMenuShowAll;
    private bool _manualBatteryOverride;
    private bool _manualNightOverride;
    private string? _draggedDockAppId;
    private IntPtr _mainHwnd;
    private Nox.Platform.Windows.WindowsWinKeyInterceptor? _winKeyInterceptor;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    public string ActiveMaterialDescription => _glassController.ActiveMaterialDescription;

    public MainWindow(NoxAppHost host)
    {
        _host = host;
        InitializeComponent();

        IntPtr hwnd = WindowNative.GetWindowHandle(this);
        _mainHwnd = hwnd;
        Microsoft.UI.WindowId winId = Win32Interop.GetWindowIdFromWindow(hwnd);
        _appWindow = AppWindow.GetFromWindowId(winId);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "nox-icon.ico");
        if (File.Exists(iconPath)) _appWindow.SetIcon(iconPath);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppDragRegion);

        _glassController = new NoxGlassController(this);
        ApplyVisualSettings(_host.Settings);
        ApplyDesktopMode(_host.Settings.DesktopMode);

        // Events abonnieren
        _host.SettingsChanged += OnSettingsChanged;
        _host.NavigateRequested += view => OpenViewAsWindow(view);
        _host.RouteRequested += HandleRouteDecision;
        _host.QuickPromptRequested += OnQuickPromptRequested;
        _host.ToastRequested += ShowToast;
        _host.VoiceStateChanged += OnHostVoiceStateChanged;
        _host.VoiceOverlayRequested += () => DispatcherQueue.TryEnqueue(ToggleVoiceOverlay);
        _host.Notifications.Changed += () => DispatcherQueue.TryEnqueue(RenderNotifications);
        _host.GamingMonitor.GameDetected += OnGameDetected;
        _host.GamingMonitor.GameExited += OnGameExited;
        Activated += (_, e) => _glassController.UpdateActivationState(e.WindowActivationState != WindowActivationState.Deactivated);
        Closed += OnWindowClosed;

        // Tray & globale Win32-Hotkeys via RegisterHotKey (konfliktsicher, kein Keylogging).
        // Hinweis: Der optionale Solo-Win-Key-Interceptor nutzt separat einen foreground-begrenzten WH_KEYBOARD_LL-Hook.
        _host.ShellHost.OpenRequested += () => DispatcherQueue.TryEnqueue(RestoreWindow);
        _host.ShellHost.SearchRequested += () => DispatcherQueue.TryEnqueue(() => { RestoreWindow(); ShowSearchOverlay(); });
        _host.ShellHost.RunRequested += () => DispatcherQueue.TryEnqueue(() => { RestoreWindow(); ShowRunOverlay(); });
        _host.ShellHost.ExplorerRequested += () => DispatcherQueue.TryEnqueue(() => { RestoreWindow(); OpenAppWindow("explorer"); });
        _host.ShellHost.SettingsRequested += () => DispatcherQueue.TryEnqueue(() => { RestoreWindow(); OpenAppWindow("settings"); });
        _host.ShellHost.TerminalRequested += () => DispatcherQueue.TryEnqueue(() => { RestoreWindow(); OpenAppWindow("terminal"); });
        _host.ShellHost.MonitorRequested += () => DispatcherQueue.TryEnqueue(() => { RestoreWindow(); OpenAppWindow("monitor"); });
        _host.ShellHost.ControlCenterRequested += () => DispatcherQueue.TryEnqueue(() => { RestoreWindow(); ToggleControlCenterPopover(); });
        _host.ShellHost.IntelligenceRequested += () => DispatcherQueue.TryEnqueue(() => { RestoreWindow(); OpenAppWindow("intelligence"); });
        _host.ShellHost.BackToWindowsRequested += () => DispatcherQueue.TryEnqueue(ReturnToWindowsSafely);
        _host.ShellHost.RecoveryRequested += () => DispatcherQueue.TryEnqueue(LaunchRecoveryTool);
        _host.ShellHost.ExitRequested += () => DispatcherQueue.TryEnqueue(SafeExitNox);
        _host.ShellHost.Start(iconPath);

        // Physische Windows-Taste (Solo-Tap -> Nox Start Menu, Win+L etc. 100 % nativ, kein Keylogger!)
        _winKeyInterceptor = new Nox.Platform.Windows.WindowsWinKeyInterceptor
        {
            IsEnabledCallback = () => _host.Settings.CaptureWindowsKeyInImmersive,
            IsNoxForegroundOrStartOpenCallback = () =>
                GetForegroundWindow() == _mainHwnd || StartMenuOverlay.Visibility == Visibility.Visible,
            IsGamingModeActiveCallback = () => _host.GamingMonitor.IsGamingModeActive
        };
        _winKeyInterceptor.StartMenuToggleRequested += () => DispatcherQueue.TryEnqueue(ToggleStartMenu);
        if (_host.Settings.CaptureWindowsKeyInImmersive)
        {
            _winKeyInterceptor.Install();
        }

        // Timer
        PerformanceProfileSpec perfSpec = AdaptivePerformanceProfiles.GetSpec(_host.Settings.PerformanceProfile);
        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(perfSpec.TelemetryIntervalMs) };
        _statusTimer.Tick += async (_, _) => await RefreshLiveTelemetryAndGamingAsync();
        _statusTimer.Start();

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); ToastBanner.Visibility = Visibility.Collapsed; };

        _saveBoundsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _saveBoundsTimer.Tick += async (_, _) =>
        {
            _saveBoundsTimer.Stop();
            await PersistWindowBoundsAsync();
        };

        BuildDesktopIcons();
        BuildDock();
        RenderNotifications();
        _ = RefreshLiveTelemetryAndGamingAsync();
        _ = PreloadInstalledAppsAsync();
        _ = CheckProactiveRemindersOnStartupAsync();

        // Optionale Demo-/QA-Flags verarbeiten (z. B. --open-window=home,intelligence --open-overlay=search)
        ApplyStartupArguments();
    }

    private void ApplyStartupArguments()
    {
        string[] args = Environment.GetCommandLineArgs();
        string? openWin = args.FirstOrDefault(a => a.StartsWith("--open-window=", StringComparison.OrdinalIgnoreCase));
        string? overlay = args.FirstOrDefault(a => a.StartsWith("--open-overlay=", StringComparison.OrdinalIgnoreCase));
        if (openWin is null && overlay is null) return;

        void RunArgs()
        {
            if (openWin is not null)
            {
                string val = openWin.Split('=')[1];
                foreach (string id in val.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    OpenAppWindow(id);
                }
            }

            if (overlay is not null)
            {
                string val = overlay.Split('=')[1].ToLowerInvariant();
                if (val == "search") ShowSearchOverlay();
                else if (val == "run") ShowRunOverlay();
                else if (val == "start") ToggleStartMenu();
                else if (val == "power") TogglePowerCenter();
                else if (val == "modes") ToggleModeCenter();
                else if (val == "calendar") ToggleCalendar();
                else if (val == "voice") ToggleVoiceOverlay();
                else if (val == "control") ToggleControlCenterPopover();
                else if (val == "multitasking") ToggleMultitaskingOverlay();
                else if (val == "notifications") ToggleNotifications();
            }
        }

        if (WindowCanvas.IsLoaded && WindowCanvas.ActualWidth > 100)
        {
            DispatcherQueue.TryEnqueue(RunArgs);
        }
        else
        {
            void OnLoaded(object s, RoutedEventArgs e)
            {
                WindowCanvas.Loaded -= OnLoaded;
                DispatcherQueue.TryEnqueue(RunArgs);
            }
            WindowCanvas.Loaded += OnLoaded;
        }
    }

    private async Task PreloadInstalledAppsAsync()
    {
        try
        {
            IReadOnlyList<InstalledAppEntry> apps = await _host.AppCatalog.GetInstalledAppsAsync(false);
            _cachedInstalledApps = apps.ToList();
        }
        catch { }
    }

    // =========================================================================
    // LAYER 1: Wallpaper Engine & Material System 2.0
    // =========================================================================

    public void ApplyVisualSettings(NoxSettingsModel settings)
    {
        NoxMaterialSpec mat = NoxMaterialSystem.GetMaterial(settings.MaterialVariant);
        NoxWallpaperEntry wp = NoxMaterialSystem.GetWallpaper(settings.WallpaperPreset);
        bool isLight = wp.IsLightVariant && string.IsNullOrWhiteSpace(settings.CustomWallpaperPath);

        _glassController.ApplyMaterial(settings.MaterialVariant, isLight);
        NoxGlassController.ApplyAccentResources(Application.Current.Resources, settings.AccentColorHex, settings.SecondaryAccentHex);
        LoadWallpaper(settings, wp);

        // Live-Branding (Name, Tagline & Anzeigename)
        string brandName = string.IsNullOrWhiteSpace(settings.BrandName) ? NoxConstants.ProductName : settings.BrandName;
        string brandTagline = string.IsNullOrWhiteSpace(settings.BrandTagline) ? NoxConstants.Tagline : settings.BrandTagline;
        string userDisplayName = string.IsNullOrWhiteSpace(settings.UserProfile?.DisplayName) ? NoxConstants.OwnerDisplayName : settings.UserProfile.DisplayName;
        Title = $"{brandName} — KI-native Systemumgebung";
        ActiveAppLabel.Text = $"{brandName} Desktop";
        DesktopTaglineText.Text = $"{brandName.ToUpperInvariant()} · {brandTagline}";
        StartMenuUserNameText.Text = userDisplayName;
        StartMenuModesBadge.Text = $"{brandName} · {NoxMaterialSystem.GetProfile(settings.DesignProfile).DisplayName}";
        double fontScale = Math.Clamp(settings.UiFontScale <= 0 ? 1.0 : settings.UiFontScale, 0.85, 1.35);
        DesktopHeroClock.FontSize = Math.Round(76 * fontScale);
        DesktopGreetingText.FontSize = Math.Round(12 * fontScale);

        // Adaptive System Bar, Hintergrundfarbe & Dock Tönung
        if (NoxDesignTokens.TryNormalizeHexColor(settings.CustomBackgroundHex, out string customBg))
        {
            RootGrid.Background = NoxGlassController.CreateBrushFromHex(customBg);
            WallpaperTintOverlay.Background = NoxGlassController.CreateBrushFromHex(customBg, alpha: 185);
        }
        else
        {
            RootGrid.Background = NoxGlassController.CreateBrushFromHex("#FF090A0E");
            WallpaperTintOverlay.Background = isLight
                ? new SolidColorBrush(Color.FromArgb(40, 235, 240, 250))
                : new SolidColorBrush(Color.FromArgb(26, 5, 7, 14));
        }

        SystemBar.Background = NoxGlassController.CreateBrushFromHex(mat.DockFillHex);
        DockContainer.Background = NoxGlassController.CreateBrushFromHex(mat.DockFillHex);
        DockContainer.BorderBrush = NoxGlassController.CreateBrushFromHex(mat.RimTopHex);

        // Desktop-Layer Sichtbarkeit
        DesktopIconsScroll.Visibility = settings.ShowDesktopIcons ? Visibility.Visible : Visibility.Collapsed;
        DesktopWidgetsPanel.Visibility = settings.ShowDesktopWidgets && !settings.FocusModeEnabled ? Visibility.Visible : Visibility.Collapsed;
        NightModeOverlay.Visibility = settings.NightModeEnabled ? Visibility.Visible : Visibility.Collapsed;
        BarTelemetryText.Visibility = settings.ShowSystemBarTelemetry ? Visibility.Visible : Visibility.Collapsed;
        BarClockText.Visibility = settings.ShowSystemBarClockCenter ? Visibility.Visible : Visibility.Collapsed;
        BackToWindowsText.Text = _host.L("BackToWindows");

        // Windows-Tasten-Interceptor dynamisch synchronisieren
        if (_winKeyInterceptor is not null)
        {
            if (settings.CaptureWindowsKeyInImmersive && !_winKeyInterceptor.IsInstalled) _winKeyInterceptor.Install();
            else if (!settings.CaptureWindowsKeyInImmersive && _winKeyInterceptor.IsInstalled) _winKeyInterceptor.Uninstall();
        }

        // Alle offenen Fenster auf neues Material aktualisieren
        foreach (NoxFloatingWindow win in _openWindows.Values)
        {
            win.ApplyMaterial(mat, win.IsFocusedWindow);
        }

        ApplyDockLayout(settings);
        BuildDock();

        PerformanceProfileSpec perfSpec = AdaptivePerformanceProfiles.GetSpec(settings.PerformanceProfile);
        if (_statusTimer is not null)
        {
            _statusTimer.Interval = TimeSpan.FromMilliseconds(perfSpec.TelemetryIntervalMs);
        }
    }

    private void LoadWallpaper(NoxSettingsModel settings, NoxWallpaperEntry wp)
    {
        try
        {
            if (NoxMaterialSystem.IsAllowedCustomWallpaperFile(settings.CustomWallpaperPath))
            {
                WallpaperImage.Source = new BitmapImage(new Uri(settings.CustomWallpaperPath!));
                return;
            }

            string candidate = Path.Combine(AppContext.BaseDirectory, wp.AssetRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                WallpaperImage.Source = new BitmapImage(new Uri(candidate));
            }
        }
        catch { }
    }

    public void ApplyDesktopMode(NoxDesktopMode mode)
    {
        if (mode == NoxDesktopMode.ImmersiveDesktop)
        {
            // Native FullScreen-Präsentation: Windows-Taskleiste verschwindet sauber, explorer.exe bleibt 100 % unangetastet!
            _appWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
        else
        {
            _appWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
            if (_appWindow.Presenter is OverlappedPresenter p)
            {
                p.Restore();
                _appWindow.Resize(new SizeInt32(1380, 840));
            }
        }
    }

    public void ApplyShellMode(NoxShellMode mode) =>
        ApplyDesktopMode(mode switch
        {
            NoxShellMode.Desktop => NoxDesktopMode.ImmersiveDesktop,
            NoxShellMode.Performance => NoxDesktopMode.Performance,
            _ => NoxDesktopMode.Standard
        });

    // =========================================================================
    // LAYER 2: Desktop Icons
    // =========================================================================

    private void BuildDesktopIcons()
    {
        DesktopIconsPanel.Children.Clear();
        foreach (NoxAppDescriptor app in NoxMaterialSystem.DefaultApps.Where(a => a.ShowOnDesktop))
        {
            var stack = new StackPanel { Spacing = 5, HorizontalAlignment = HorizontalAlignment.Center, Width = 78 };
            Grid icon = NoxIconFactory.CreateAppSquircle(app, 52);
            stack.Children.Add(icon);
            stack.Children.Add(new TextBlock
            {
                Text = app.ShortLabel,
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                Foreground = new SolidColorBrush(Color.FromArgb(245, 245, 248, 255))
            });

            var tile = new Button
            {
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Colors.Transparent),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(6, 7, 6, 7),
                UseSystemFocusVisuals = false,
                Content = stack
            };
            tile.GotFocus += (_, _) =>
            {
                tile.Background = new SolidColorBrush(Color.FromArgb(40, 118, 184, 255));
                tile.BorderBrush = new SolidColorBrush(Color.FromArgb(110, 149, 107, 255));
            };
            tile.LostFocus += (_, _) =>
            {
                tile.Background = new SolidColorBrush(Colors.Transparent);
                tile.BorderBrush = new SolidColorBrush(Colors.Transparent);
            };
            tile.PointerEntered += (_, _) =>
            {
                tile.Background = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255));
                tile.BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
                NoxMotion.AnimateScale(icon, 1.08f, ShouldAnimate());
            };
            tile.PointerExited += (_, _) =>
            {
                tile.Background = new SolidColorBrush(Colors.Transparent);
                tile.BorderBrush = new SolidColorBrush(Colors.Transparent);
                NoxMotion.AnimateScale(icon, 1.0f, ShouldAnimate());
            };
            tile.Click += (_, _) => LaunchDescriptor(app);
            ToolTipService.SetToolTip(tile, $"{app.DisplayName} öffnen");
            DesktopIconsPanel.Children.Add(tile);
        }
    }

    // =========================================================================
    // LAYER 3: Floating App Window Management
    // =========================================================================

    public void OpenViewAsWindow(NoxViewKind view)
    {
        NoxAppDescriptor? desc = NoxMaterialSystem.DefaultApps.FirstOrDefault(a => a.ViewKind == view);
        if (desc is not null) OpenAppWindow(desc.AppId);
        else if (view == NoxViewKind.ControlCenter) ToggleControlCenterPopover();
    }

    public void OpenAppWindow(string appId)
    {
        NoxAppDescriptor? desc = NoxMaterialSystem.DefaultApps.FirstOrDefault(a => string.Equals(a.AppId, appId, StringComparison.OrdinalIgnoreCase));
        if (desc is null) return;
        LaunchDescriptor(desc);
    }

    private void LaunchDescriptor(NoxAppDescriptor desc)
    {
        HideAllOverlays();

        if (_dockButtons.TryGetValue(desc.AppId, out Button? dockBtn))
        {
            NoxMotion2.AnimateDockBounce(dockBtn, ShouldAnimate());
        }

        if (desc.IsExternal)
        {
            if (desc.ExternalTarget == "nox-notes")
            {
                if (!NoxAppHost.TryStartNoxNotesApp(out string err)) ShowToast(err);
                else ShowToast("Nox Notes gestartet.");
            }
            else if (desc.ExternalTarget == "explorer.exe")
            {
                if (!_host.ProcessLauncher.TryOpenExplorerTaskbarOrFolder(out string err)) ShowToast(err);
            }
            return;
        }

        double cw = WindowCanvas.ActualWidth > 100 ? WindowCanvas.ActualWidth : 1920;
        double ch = WindowCanvas.ActualHeight > 100 ? WindowCanvas.ActualHeight : 1042;
        double usableH = Math.Max(360, ch - (_host.Settings.DockPosition == NoxDockPosition.Bottom && !_host.Settings.DockAutoHide ? 96 : 20));

        if (_openWindows.TryGetValue(desc.AppId, out NoxFloatingWindow? existing))
        {
            existing.Visibility = Visibility.Visible;
            _host.WindowManager.SetMinimized(desc.AppId, false);
            FocusWindow(existing);
            RefreshViewIfNeeded(desc.ViewKind);
            BuildDock();
            return;
        }

        UIElement content = GetOrCreateView(desc.ViewKind!.Value);
        var win = new NoxFloatingWindow(desc, content, WindowCanvas);

        NoxWindowBoundsRecord? saved = _host.Settings.RestoreWindowSession
            ? _host.Settings.SavedWindows.FirstOrDefault(w => string.Equals(w.AppId, desc.AppId, StringComparison.OrdinalIgnoreCase))
            : null;
        NoxWindowBoundsRecord bounds = _host.WindowManager.OpenOrFocus(desc.AppId, desc.DefaultWidth, desc.DefaultHeight, cw, usableH, saved);

        ApplyRectToWindow(win, bounds.IsMaximized
            ? _host.WindowManager.ComputeSnapRect(NoxSnapZone.Maximized, cw, usableH)
            : new NoxRect(bounds.X, bounds.Y, bounds.Width, bounds.Height));

        win.FocusRequested += FocusWindow;
        win.MinimizeRequested += w =>
        {
            w.Visibility = Visibility.Collapsed;
            _host.WindowManager.SetMinimized(w.AppDescriptor.AppId, true);
            UpdateActiveAppLabel();
            BuildDock();
        };
        win.MaximizeToggleRequested += w =>
        {
            double curW = WindowCanvas.ActualWidth > 100 ? WindowCanvas.ActualWidth : 1920;
            double curH = Math.Max(360, (WindowCanvas.ActualHeight > 100 ? WindowCanvas.ActualHeight : 1042) - 96);
            NoxWindowBoundsRecord next = _host.WindowManager.ToggleMaximize(w.AppDescriptor.AppId, curW, curH);
            ApplyRectToWindow(w, next.IsMaximized
                ? _host.WindowManager.ComputeSnapRect(NoxSnapZone.Maximized, curW, curH)
                : new NoxRect(next.X, next.Y, next.Width, next.Height));
            ScheduleSaveBounds();
        };
        win.SnapRequested += (w, zone) =>
        {
            double curW = WindowCanvas.ActualWidth > 100 ? WindowCanvas.ActualWidth : 1920;
            double curH = Math.Max(360, (WindowCanvas.ActualHeight > 100 ? WindowCanvas.ActualHeight : 1042) - 96);
            NoxRect rect = _host.WindowManager.ComputeSnapRect(zone, curW, curH);
            ApplyRectToWindow(w, rect);
            _host.WindowManager.UpdateBounds(w.AppDescriptor.AppId, rect.X, rect.Y, rect.Width, rect.Height, curW, curH);
            ScheduleSaveBounds();
        };
        win.CloseRequested += CloseWindow;
        win.BoundsChanged += (w, x, y, width, height) =>
        {
            _host.WindowManager.UpdateBounds(w.AppDescriptor.AppId, x, y, width, height, WindowCanvas.ActualWidth, WindowCanvas.ActualHeight);
            ScheduleSaveBounds();
        };

        _openWindows[desc.AppId] = win;
        WindowCanvas.Children.Add(win);
        FocusWindow(win);
        NoxMotion2.AnimateWindowOpen(win, ShouldAnimate());
        RefreshViewIfNeeded(desc.ViewKind);
        BuildDock();
        ScheduleSaveBounds();
    }

    private UIElement GetOrCreateView(NoxViewKind kind)
    {
        string key = kind.ToString();
        if (_viewCache.TryGetValue(key, out UIElement? existing)) return existing;

        UIElement created = kind switch
        {
            NoxViewKind.Home => new HomeView(_host),
            NoxViewKind.Launcher => new LauncherView(_host),
            NoxViewKind.Browser => new BrowserView(_host),
            NoxViewKind.Intelligence => new IntelligenceView(_host),
            NoxViewKind.Gaming => new GamingView(_host),
            NoxViewKind.Memory => new MemoryView(_host),
            NoxViewKind.Settings => new SettingsView(_host, this),
            NoxViewKind.Explorer => new ExplorerView(_host),
            NoxViewKind.Terminal => new TerminalView(_host),
            NoxViewKind.SystemMonitor => new SystemMonitorView(_host),
            NoxViewKind.AppManager => new AppManagerView(_host),
            NoxViewKind.Notes => new NotesView(_host),
            NoxViewKind.Calculator => new CalculatorView(_host),
            NoxViewKind.Gallery => new GalleryView(_host),
            NoxViewKind.Diagnostics => new DiagnosticsView(_host),
            NoxViewKind.Agents => new AgentsView(_host),
            NoxViewKind.Evolution => new EvolutionView(_host),
            NoxViewKind.Devices => new DevicesView(_host, this),
            _ => new HomeView(_host)
        };
        _viewCache[key] = created;
        return created;
    }

    private void HandleRouteDecision(NoxRouteDecision decision)
    {
        if (!decision.HandledByNox)
        {
            if (!string.IsNullOrWhiteSpace(decision.Argument))
            {
                if (!_host.ProcessLauncher.TryRevealPath(decision.Argument, out string err)) ShowToast(err);
                else ShowToast($"Windows-Fallback: {decision.Argument}");
            }
            return;
        }

        OpenAppWindow(decision.TargetAppId);
        if (string.IsNullOrWhiteSpace(decision.Argument)) return;

        if (decision.TargetAppId == "agents" && decision.Argument == "mcp" &&
            _viewCache.TryGetValue(nameof(NoxViewKind.Agents), out var agents) && agents is AgentsView av)
        {
            av.SelectTab("mcp");
        }
        else if (decision.TargetAppId == "explorer" && _viewCache.TryGetValue(nameof(NoxViewKind.Explorer), out UIElement? ex) && ex is ExplorerView ev)
        {
            ev.OpenPath(decision.Argument);
        }
        else if (decision.TargetAppId == "notes" && _viewCache.TryGetValue(nameof(NoxViewKind.Notes), out UIElement? nt) && nt is NotesView nv)
        {
            nv.OpenExternalFile(decision.Argument);
        }
        else if (decision.TargetAppId == "gallery" && _viewCache.TryGetValue(nameof(NoxViewKind.Gallery), out UIElement? gl) && gl is GalleryView gv)
        {
            gv.OpenImage(decision.Argument);
        }
    }

    private void RefreshViewIfNeeded(NoxViewKind? kind)
    {
        if (kind is null || !_viewCache.TryGetValue(kind.Value.ToString(), out UIElement? el)) return;
        if (el is HomeView hv) _ = hv.RefreshAsync();
        else if (el is LauncherView lv) _ = lv.EnsureLoadedAsync();
        else if (el is BrowserView bv) _ = bv.EnsureInitializedAsync();
        else if (el is GamingView gv) _ = gv.RefreshAsync();
        else if (el is MemoryView mv) _ = mv.RefreshAsync();
        else if (el is SettingsView sv) sv.Refresh();
        else if (el is ExplorerView ev) ev.Refresh();
        else if (el is SystemMonitorView smv) _ = smv.RefreshAsync();
        else if (el is AppManagerView amv) _ = amv.RefreshAsync();
        else if (el is DiagnosticsView dv) dv.Refresh();
    }

    private void FocusWindow(NoxFloatingWindow target)
    {
        int z = _host.WindowManager.Focus(target.AppDescriptor.AppId);
        Canvas.SetZIndex(target, z);
        NoxMaterialSpec mat = NoxMaterialSystem.GetMaterial(_host.Settings.MaterialVariant);
        foreach (NoxFloatingWindow w in _openWindows.Values)
        {
            w.ApplyMaterial(mat, w == target);
        }
        UpdateActiveAppLabel();
        BuildDock();
    }

    private void CloseWindow(NoxFloatingWindow win)
    {
        if (win.AppDescriptor.ViewKind == NoxViewKind.Devices &&
            _viewCache.Remove(nameof(NoxViewKind.Devices), out var view) && view is DevicesView devices)
            devices.Dispose();
        _openWindows.Remove(win.AppDescriptor.AppId);
        WindowCanvas.Children.Remove(win);
        _host.WindowManager.Close(win.AppDescriptor.AppId);
        UpdateActiveAppLabel();
        BuildDock();
        ScheduleSaveBounds();
    }

    private static void ApplyRectToWindow(NoxFloatingWindow win, NoxRect rect)
    {
        win.Width = rect.Width;
        win.Height = rect.Height;
        Canvas.SetLeft(win, rect.X);
        Canvas.SetTop(win, rect.Y);
    }

    private void UpdateActiveAppLabel()
    {
        string? fid = _host.WindowManager.FocusedAppId;
        if (fid is not null && _openWindows.TryGetValue(fid, out NoxFloatingWindow? win))
        {
            ActiveAppLabel.Text = win.AppDescriptor.DisplayName;
        }
        else
        {
            ActiveAppLabel.Text = "Nox Desktop";
        }
    }

    private void OnWindowCanvasSizeChanged(object sender, SizeChangedEventArgs e)
    {
        double cw = e.NewSize.Width;
        double ch = Math.Max(360, e.NewSize.Height - 96);
        foreach (var (id, win) in _openWindows)
        {
            NoxWindowBoundsRecord? st = _host.WindowManager.GetState(id);
            if (st is { IsMaximized: true })
            {
                ApplyRectToWindow(win, _host.WindowManager.ComputeSnapRect(NoxSnapZone.Maximized, cw, ch));
            }
        }
    }

    private void ScheduleSaveBounds()
    {
        _saveBoundsTimer.Stop();
        _saveBoundsTimer.Start();
    }

    private async Task PersistWindowBoundsAsync()
    {
        if (!_host.Settings.RestoreWindowSession) return;
        List<NoxWindowBoundsRecord> saved = _host.WindowManager.GetAllStates().ToList();
        await _host.SettingsStore.SaveAsync(_host.Settings with { SavedWindows = saved });
    }

    // =========================================================================
    // LAYER 4: Floating Dock 2.0 (Drag-and-Drop, Context Menu, Size, Position, Auto-Hide)
    // =========================================================================

    private void ApplyDockLayout(NoxSettingsModel settings)
    {
        bool isVertical = settings.DockPosition is NoxDockPosition.Left or NoxDockPosition.Right;
        DockItemsPanel.Orientation = isVertical ? Orientation.Vertical : Orientation.Horizontal;

        DockTriggerZone.HorizontalAlignment = settings.DockPosition switch
        {
            NoxDockPosition.Left => HorizontalAlignment.Left,
            NoxDockPosition.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        DockTriggerZone.VerticalAlignment = isVertical ? VerticalAlignment.Center : VerticalAlignment.Bottom;
        DockContainer.Opacity = settings.DockAutoHide && _dockAutoHidden ? 0.14 : 1.0;
    }

    private void BuildDock()
    {
        DockItemsPanel.Children.Clear();
        _dockButtons.Clear();

        double iconSize = _host.Settings.DockSize switch
        {
            NoxDockSize.Compact => 38,
            NoxDockSize.Large => 54,
            _ => 46
        };

        List<string> pinnedIds = _host.Settings.DockPinnedAppIds is { Count: > 0 }
            ? _host.Settings.DockPinnedAppIds
            : NoxMaterialSystem.DefaultApps.Select(a => a.AppId).ToList();

        foreach (string appId in pinnedIds)
        {
            NoxAppDescriptor? app = NoxMaterialSystem.DefaultApps.FirstOrDefault(a => string.Equals(a.AppId, appId, StringComparison.OrdinalIgnoreCase));
            if (app is null) continue;

            bool isOpen = _host.WindowManager.IsOpen(app.AppId);
            bool isFocused = string.Equals(_host.WindowManager.FocusedAppId, app.AppId, StringComparison.OrdinalIgnoreCase) && isOpen;

            var itemStack = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center };
            Grid squircle = NoxIconFactory.CreateAppSquircle(app, iconSize);
            itemStack.Children.Add(squircle);

            // Running indicator dot
            itemStack.Children.Add(new Border
            {
                Width = isFocused ? 14 : (isOpen ? 6 : 4),
                Height = 4,
                CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = isFocused
                    ? (Brush)Application.Current.Resources["NoxIceBlueBrush"]
                    : isOpen
                        ? new SolidColorBrush(Color.FromArgb(200, 220, 226, 240))
                        : new SolidColorBrush(Colors.Transparent)
            });

            var btn = new Button
            {
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2),
                CornerRadius = new CornerRadius(14),
                CanDrag = true,
                AllowDrop = true,
                Tag = app.AppId,
                Content = itemStack
            };

            ToolTipService.SetToolTip(btn, app.DisplayName);
            btn.Click += (_, _) => LaunchDescriptor(app);
            btn.PointerEntered += (_, _) => NoxMotion.AnimateScale(squircle, 1.18f, ShouldAnimate());
            btn.PointerExited += (_, _) => NoxMotion.AnimateScale(squircle, 1.0f, ShouldAnimate());

            // Drag-and-Drop Sortierung
            btn.DragStarting += (_, args) =>
            {
                _draggedDockAppId = app.AppId;
                args.Data.SetText(app.AppId);
                args.Data.RequestedOperation = DataPackageOperation.Move;
            };
            btn.DragOver += (_, args) => args.AcceptedOperation = DataPackageOperation.Move;
            btn.Drop += async (_, _) =>
            {
                if (string.IsNullOrEmpty(_draggedDockAppId) || string.Equals(_draggedDockAppId, app.AppId, StringComparison.OrdinalIgnoreCase)) return;
                List<string> order = [.. pinnedIds];
                int from = order.IndexOf(_draggedDockAppId);
                int to = order.IndexOf(app.AppId);
                if (from >= 0 && to >= 0)
                {
                    order.RemoveAt(from);
                    order.Insert(to, _draggedDockAppId);
                    await _host.UpdateSettingsAsync(_host.Settings with { DockPinnedAppIds = order });
                }
                _draggedDockAppId = null;
            };

            // Kontextmenü
            btn.ContextFlyout = BuildDockContextMenu(app, isOpen);

            _dockButtons[app.AppId] = btn;
            DockItemsPanel.Children.Add(btn);
        }
    }

    private MenuFlyout BuildDockContextMenu(NoxAppDescriptor app, bool isOpen)
    {
        var menu = new MenuFlyout();
        var openItem = new MenuFlyoutItem { Text = isOpen ? "In den Vordergrund" : "Öffnen" };
        openItem.Click += (_, _) => LaunchDescriptor(app);
        menu.Items.Add(openItem);

        if (isOpen && _openWindows.TryGetValue(app.AppId, out NoxFloatingWindow? win))
        {
            var left = new MenuFlyoutItem { Text = "Links ausrichten" };
            left.Click += (_, _) =>
            {
                NoxRect r = _host.WindowManager.ComputeSnapRect(NoxSnapZone.LeftHalf, WindowCanvas.ActualWidth, Math.Max(360, WindowCanvas.ActualHeight - 96));
                ApplyRectToWindow(win, r);
            };
            var right = new MenuFlyoutItem { Text = "Rechts ausrichten" };
            right.Click += (_, _) =>
            {
                NoxRect r = _host.WindowManager.ComputeSnapRect(NoxSnapZone.RightHalf, WindowCanvas.ActualWidth, Math.Max(360, WindowCanvas.ActualHeight - 96));
                ApplyRectToWindow(win, r);
            };
            var close = new MenuFlyoutItem { Text = "Fenster schließen" };
            close.Click += (_, _) => CloseWindow(win);
            menu.Items.Add(new MenuFlyoutSeparator());
            menu.Items.Add(left);
            menu.Items.Add(right);
            menu.Items.Add(close);
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        var hideDock = new MenuFlyoutItem { Text = _host.Settings.DockAutoHide ? "Dock immer anzeigen" : "Dock automatisch ausblenden" };
        hideDock.Click += async (_, _) => await _host.UpdateSettingsAsync(_host.Settings with { DockAutoHide = !_host.Settings.DockAutoHide });
        menu.Items.Add(hideDock);
        return menu;
    }

    private void OnDockZonePointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _dockAutoHidden = false;
        DockContainer.Opacity = 1.0;
    }

    private void OnDockZonePointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_host.Settings.DockAutoHide)
        {
            _dockAutoHidden = true;
            DockContainer.Opacity = 0.14;
        }
    }

    // =========================================================================
    // LAYER 6: Control Center 2.0 Popover (Echtes Audio + Echte WMI-Helligkeit)
    // =========================================================================

    private void ToggleControlCenterPopover()
    {
        bool show = ControlCenterPopover.Visibility != Visibility.Visible;
        HideAllOverlays();
        if (!show) return;

        RefreshControlCenterPopover();
        ControlCenterPopover.Visibility = Visibility.Visible;
        DesktopWidgetsPanel.Opacity = 0.14;
        NoxMotion2.AnimateOverlayPop(ControlCenterPopover, ShouldAnimate());
    }

    private void RefreshControlCenterPopover()
    {
        _suppressCcSlider = true;

        AudioStateSnapshot audio = _host.AudioControl.GetState();
        CcVolumeSlider.IsEnabled = audio.IsSupported;
        CcVolumeSlider.Value = audio.VolumePercent;
        CcVolumeText.Text = audio.IsSupported ? $"{audio.VolumePercent}%" : "n. v.";

        BrightnessSnapshot br = _host.BrightnessService.GetBrightness();
        CcBrightnessSlider.IsEnabled = br.IsSupported;
        CcBrightnessSlider.Value = br.IsSupported ? br.LevelPercent : 50;
        CcBrightnessText.Text = br.IsSupported ? $"{br.LevelPercent}%" : "Einst.";

        NetworkStateSnapshot net = _host.NetworkStatus.GetState();
        CcWifiTitle.Text = string.Equals(net.ConnectionType, "Ethernet", StringComparison.OrdinalIgnoreCase) ? "Netzwerk" : "WLAN";
        CcWifiSub.Text = net.SsidOrNetworkName ?? net.ConnectionType;
        CcGamingSub.Text = _host.GamingMonitor.IsGamingModeActive ? "Aktiv" : "Aus";
        CcMotionSub.Text = _host.Settings.ReducedMotion ? "Reduziert" : "An";
        CcWidgetsSub.Text = _host.Settings.ShowDesktopWidgets ? "Sichtbar" : "Aus";
        CcAiSub.Text = _host.Settings.PrivacyMode.ToString();
        CcFooterStatusText.Text = $"Material: {_glassController.ActiveMaterialDescription}\nModus: {_host.Settings.DesktopMode} · Privacy: {_host.Settings.PrivacyMode}";

        CcProfilePanel.Children.Clear();
        CcProfilePanel.Spacing = 4;
        foreach (NoxDesignProfileSpec p in NoxMaterialSystem.DesignProfiles.Take(5))
        {
            bool active = _host.Settings.DesignProfile == p.Profile;
            string shortLabel = p.Profile switch
            {
                NoxDesignProfile.Signature => "Sign.",
                NoxDesignProfile.LiquidGlass => "Liquid",
                NoxDesignProfile.DarkSilver => "Silver",
                NoxDesignProfile.Minimal => "Minimal",
                NoxDesignProfile.Performance => "Perf",
                _ => p.DisplayName.Replace("Nox ", "")
            };
            var b = new Button
            {
                Content = shortLabel,
                FontSize = 10,
                Padding = new Thickness(8, 4, 8, 4),
                Style = (Style)Application.Current.Resources[active ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"]
            };
            ToolTipService.SetToolTip(b, p.DisplayName);
            b.Click += async (_, _) =>
            {
                await _host.UpdateSettingsAsync(NoxMaterialSystem.ApplyProfile(_host.Settings, p.Profile));
                RefreshControlCenterPopover();
            };
            CcProfilePanel.Children.Add(b);
        }

        _suppressCcSlider = false;
    }

    private void OnCcVolumeChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_suppressCcSlider || _host is null || CcVolumeText is null) return;
        int v = (int)Math.Round(e.NewValue);
        if (_host.AudioControl.TrySetVolume(v)) CcVolumeText.Text = $"{v}%";
    }

    private void OnCcBrightnessChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_suppressCcSlider || _host is null || CcBrightnessText is null) return;
        int v = (int)Math.Round(e.NewValue);
        if (_host.BrightnessService.TrySetBrightness(v, out _)) CcBrightnessText.Text = $"{v}%";
    }

    private void OnCcWifiClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:network-wifi", out _);
    private void OnCcBluetoothClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:bluetooth", out _);
    private void OnCcAiClick(object sender, RoutedEventArgs e) => OpenAppWindow("intelligence");
    private void OnOpenFullControlWindowClick(object sender, RoutedEventArgs e) { HideAllOverlays(); OpenAppWindow("settings"); }

    private async void OnCcGamingToggleClick(object sender, RoutedEventArgs e)
    {
        if (_host.GamingMonitor.IsGamingModeActive)
            await _host.UpdateSettingsAsync(_host.GamingMonitor.DeactivateGamingMode(_host.Settings));
        else
            await _host.UpdateSettingsAsync(_host.GamingMonitor.ActivateGamingMode(_host.Settings));
        RefreshControlCenterPopover();
    }

    private async void OnCcMotionToggleClick(object sender, RoutedEventArgs e)
    {
        await _host.UpdateSettingsAsync(_host.Settings with { ReducedMotion = !_host.Settings.ReducedMotion });
        RefreshControlCenterPopover();
    }

    private async void OnCcWidgetsToggleClick(object sender, RoutedEventArgs e)
    {
        await _host.UpdateSettingsAsync(_host.Settings with { ShowDesktopWidgets = !_host.Settings.ShowDesktopWidgets });
        RefreshControlCenterPopover();
    }

    private async void OnCcDesktopModeClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse(tag, out NoxDesktopMode mode))
        {
            await _host.UpdateSettingsAsync(_host.Settings with { DesktopMode = mode });
            ApplyDesktopMode(mode);
            ShowToast($"Desktop-Modus: {mode}");
            RefreshControlCenterPopover();
        }
    }

    // =========================================================================
    // LAYER 8: Universal Search (Spotlight Overlay)
    // =========================================================================

    public void ShowSearchOverlay()
    {
        bool alreadyOpen = SearchOverlay.Visibility == Visibility.Visible;
        HideAllOverlays();
        if (alreadyOpen) return;

        SearchOverlay.Visibility = Visibility.Visible;
        DesktopWidgetsPanel.Opacity = 0.22;
        DesktopIconsScroll.Opacity = 0.22;
        UniversalSearchBox.Text = string.Empty;
        RenderSearchResults(string.Empty);
        UniversalSearchBox.Focus(FocusState.Programmatic);
        NoxMotion2.AnimateOverlayPop(SearchDialog, ShouldAnimate());
    }

    private void RenderSearchResults(string query)
    {
        string q = query.Trim();
        List<SearchResultItem> items = [];

        // 0. Inline-Taschenrechner in der Universellen Suche (z. B. "= 12*4+5" oder "12*4")
        if (!string.IsNullOrEmpty(q) && (q.StartsWith('=') || q.Any(c => c is '+' or '-' or '*' or '/' or '^')))
        {
            if (NoxCalculatorEngine.TryEvaluate(q, out double calcVal, out _))
            {
                string formatted = NoxCalculatorEngine.FormatResult(calcVal);
                items.Add(new SearchResultItem("Rechner", $"= {formatted}", "Ergebnis in Zwischenablage kopieren & Nox Rechner öffnen", "\uE8EF", () =>
                {
                    var pkg = new DataPackage();
                    pkg.SetText(formatted);
                    Clipboard.SetContent(pkg);
                    OpenAppWindow("calculator");
                    ShowToast($"Kopiert: {formatted}");
                }));
            }
        }

        // 1. Nox-Anwendungen (Fuzzy + DE/EN-Schlüsselwörter via NoxSearchEngine)
        foreach (NoxAppDescriptor app in NoxMaterialSystem.DefaultApps)
        {
            string kw = NoxSearchEngine.GetBilingualKeywords(app.AppId);
            if (string.IsNullOrEmpty(q) || NoxSearchEngine.Score(q, app.DisplayName, app.ShortLabel, kw) > 0)
            {
                items.Add(new SearchResultItem("Nox-App", app.DisplayName, app.IsExternal ? "Extern / SDK" : "Nox Native Anwendung", app.Glyph, () => LaunchDescriptor(app)));
            }
        }

        // 2. Schnellbefehle
        if (string.IsNullOrEmpty(q) || "zurück windows".Contains(q, StringComparison.OrdinalIgnoreCase) || "beenden".Contains(q, StringComparison.OrdinalIgnoreCase))
            items.Add(new SearchResultItem("Befehl", "Zurück zu Windows", "Nox sicher minimieren (Strg+Alt+Umschalt+X)", "\uE72B", ReturnToWindowsSafely));
        if (string.IsNullOrEmpty(q) || "wallpaper hintergrund design".Contains(q, StringComparison.OrdinalIgnoreCase))
            items.Add(new SearchResultItem("Einstellung", "Hintergrund & Liquid Glass anpassen", "Erscheinungsbild & 6 Designprofile", "\uE771", () => OpenAppWindow("settings")));
        if (!string.IsNullOrEmpty(q))
            items.Add(new SearchResultItem("Nox KI", $"Nox fragen: „{q}“", "Direkt in Nox KI öffnen", "\uE99A", () => OnQuickPromptRequested(q, false, "search")));

        // 3. Installierte Windows-Apps
        foreach (InstalledAppEntry winApp in _cachedInstalledApps)
        {
            if (!string.IsNullOrEmpty(q) && winApp.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                items.Add(new SearchResultItem("Windows-App", winApp.DisplayName, winApp.Source, "\uE71D", () =>
                {
                    HideAllOverlays();
                    if (!_host.ProcessLauncher.TryLaunchApp(winApp, out string err)) ShowToast(err);
                }));
            }
        }

        _currentSearchResults = items.Take(8).ToList();
        _selectedSearchIndex = _currentSearchResults.Count > 0 ? 0 : -1;
        DrawSearchList();
    }

    private void DrawSearchList()
    {
        SearchResultsPanel.Children.Clear();
        for (int i = 0; i < _currentSearchResults.Count; i++)
        {
            SearchResultItem item = _currentSearchResults[i];
            bool selected = i == _selectedSearchIndex;
            int idx = i;
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 7, 12, 7),
                Background = selected
                    ? new SolidColorBrush(Color.FromArgb(72, 118, 184, 255))
                    : new SolidColorBrush(Colors.Transparent),
                BorderBrush = selected
                    ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"]
                    : new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(1)
            };

            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new FontIcon { Glyph = item.Glyph, FontSize = 17, Foreground = (Brush)Application.Current.Resources["NoxIceBlueBrush"], VerticalAlignment = VerticalAlignment.Center });
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = item.Title, FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] });
            info.Children.Add(new TextBlock { Text = item.Subtitle, FontSize = 11, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] });
            Grid.SetColumn(info, 1);
            row.Children.Add(info);

            var badge = new TextBlock { Text = item.Group, FontSize = 10, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"], VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(badge, 2);
            row.Children.Add(badge);

            btn.Content = row;
            btn.Click += (_, _) => _currentSearchResults[idx].Execute();
            SearchResultsPanel.Children.Add(btn);
        }
    }

    private void OnUniversalSearchChanged(object sender, TextChangedEventArgs e) => RenderSearchResults(UniversalSearchBox.Text);

    private void OnUniversalSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Down && _currentSearchResults.Count > 0)
        {
            _selectedSearchIndex = (_selectedSearchIndex + 1) % _currentSearchResults.Count;
            DrawSearchList();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Up && _currentSearchResults.Count > 0)
        {
            _selectedSearchIndex = (_selectedSearchIndex - 1 + _currentSearchResults.Count) % _currentSearchResults.Count;
            DrawSearchList();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter && _selectedSearchIndex >= 0 && _selectedSearchIndex < _currentSearchResults.Count)
        {
            _currentSearchResults[_selectedSearchIndex].Execute();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Escape)
        {
            HideAllOverlays();
            e.Handled = true;
        }
    }

    private void OnSearchBackdropTapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, SearchOverlay)) HideAllOverlays();
    }

    // =========================================================================
    // LAYER 9: Multitasking Overview (Arbeitsbereiche + Geöffnete Fenster)
    // =========================================================================

    private void ToggleMultitaskingOverlay()
    {
        bool show = MultitaskingOverlay.Visibility != Visibility.Visible;
        HideAllOverlays();
        if (!show) return;

        MultitaskingGrid.Children.Clear();
        MultitaskingGrid.RowDefinitions.Clear();
        MultitaskingGrid.ColumnDefinitions.Clear();

        List<NoxFloatingWindow> wins = _openWindows.Values.ToList();
        if (wins.Count == 0)
        {
            MultitaskingGrid.Children.Add(new TextBlock
            {
                Text = "Keine offenen Nox-Fenster in diesem Arbeitsbereich.\nStarte Apps über das Dock, die Desktop-Symbole oder Alt+Leertaste.",
                FontSize = 15,
                TextAlignment = TextAlignment.Center,
                Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"]
            });
        }
        else
        {
            int cols = Math.Min(3, wins.Count);
            int rows = (int)Math.Ceiling(wins.Count / (double)cols);
            for (int c = 0; c < cols; c++) MultitaskingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290) });
            for (int r = 0; r < rows; r++) MultitaskingGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(175) });

            for (int i = 0; i < wins.Count; i++)
            {
                NoxFloatingWindow w = wins[i];
                var card = new Border
                {
                    CornerRadius = new CornerRadius(18),
                    Padding = new Thickness(18),
                    Background = new SolidColorBrush(Color.FromArgb(244, 18, 22, 34)),
                    BorderBrush = w.IsFocusedWindow
                        ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"]
                        : new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)),
                    BorderThickness = new Thickness(1)
                };
                var sp = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(NoxIconFactory.CreateAppSquircle(w.AppDescriptor, 56));
                sp.Children.Add(new TextBlock { Text = w.AppDescriptor.DisplayName, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"], HorizontalAlignment = HorizontalAlignment.Center });
                var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
                var focusBtn = new Button { Content = "Öffnen", Style = (Style)Application.Current.Resources["NoxPrimaryButtonStyle"], Padding = new Thickness(12, 4, 12, 4), FontSize = 11 };
                focusBtn.Click += (_, _) => { HideAllOverlays(); LaunchDescriptor(w.AppDescriptor); };
                var closeBtn = new Button { Content = "Schließen", Style = (Style)Application.Current.Resources["NoxPillButtonStyle"], Padding = new Thickness(10, 4, 10, 4), FontSize = 11 };
                closeBtn.Click += (_, _) => { CloseWindow(w); ToggleMultitaskingOverlay(); ToggleMultitaskingOverlay(); };
                btns.Children.Add(focusBtn);
                btns.Children.Add(closeBtn);
                sp.Children.Add(btns);
                card.Child = sp;

                Grid.SetColumn(card, i % cols);
                Grid.SetRow(card, i / cols);
                MultitaskingGrid.Children.Add(card);
            }
        }

        MultitaskingOverlay.Visibility = Visibility.Visible;
        DesktopWidgetsPanel.Opacity = 0.08;
        DesktopIconsScroll.Opacity = 0.14;
        NoxMotion2.AnimateOverlayPop(MultitaskingOverlay, ShouldAnimate());
    }

    private void OnWorkspaceSwitchClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse(tag, out NoxWorkspaceKind ws))
        {
            _host.WindowManager.ActiveWorkspace = ws;
            DesktopWorkspaceLabel.Text = $"Arbeitsbereich: {ws}";
            ShowToast($"Arbeitsbereich gewechselt: {ws}");
            HideAllOverlays();
        }
    }

    private void OnMultitaskingBackdropTapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, MultitaskingOverlay)) HideAllOverlays();
    }

    // =========================================================================
    // LAYER 10: Menus, Context Menu, Notifications & Safe Exit
    // =========================================================================

    private void OnDesktopRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, DesktopArea) && !ReferenceEquals(e.OriginalSource, WindowCanvas)) return;
        var menu = new MenuFlyout();
        AddMenuItem(menu, "Nox Explorer öffnen (Strg+Alt+E)", () => OpenAppWindow("explorer"));
        AddMenuItem(menu, "Nox Terminal öffnen (Strg+Alt+T)", () => OpenAppWindow("terminal"));
        AddMenuItem(menu, "Nox System Monitor (Strg+Alt+M)", () => OpenAppWindow("monitor"));
        AddMenuItem(menu, "Nox Settings öffnen (Strg+Alt+I)", () => OpenAppWindow("settings"));
        menu.Items.Add(new MenuFlyoutSeparator());
        AddMenuItem(menu, "Nox Ausführen (Strg+Alt+R)", ShowRunOverlay);
        AddMenuItem(menu, "Universelle Suche öffnen (Alt+Leertaste)", ShowSearchOverlay);
        AddMenuItem(menu, "Nox Home Hub öffnen", () => OpenAppWindow("home"));
        AddMenuItem(menu, "Nox KI öffnen", () => OpenAppWindow("intelligence"));
        menu.Items.Add(new MenuFlyoutSeparator());
        AddMenuItem(menu, _host.Settings.ShowDesktopIcons ? "Desktop-Symbole ausblenden" : "Desktop-Symbole anzeigen",
            async () => await _host.UpdateSettingsAsync(_host.Settings with { ShowDesktopIcons = !_host.Settings.ShowDesktopIcons }));
        AddMenuItem(menu, _host.Settings.ShowDesktopWidgets ? "Widgets ausblenden" : "Widgets anzeigen",
            async () => await _host.UpdateSettingsAsync(_host.Settings with { ShowDesktopWidgets = !_host.Settings.ShowDesktopWidgets }));
        AddMenuItem(menu, "Hintergrundbild & Design ändern …", () => OpenAppWindow("settings"));
        menu.Items.Add(new MenuFlyoutSeparator());
        AddMenuItem(menu, "Zurück zu Windows", ReturnToWindowsSafely);
        menu.ShowAt(DesktopArea, e.GetPosition(DesktopArea));
    }

    private void OnMenuWindowsClick(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        AddMenuItem(menu, "Multitasking-Übersicht (F3)", ToggleMultitaskingOverlay);
        AddMenuItem(menu, "Alle Fenster minimieren (Desktop zeigen)", () =>
        {
            foreach (NoxFloatingWindow w in _openWindows.Values)
            {
                w.Visibility = Visibility.Collapsed;
                _host.WindowManager.SetMinimized(w.AppDescriptor.AppId, true);
            }
            UpdateActiveAppLabel();
            BuildDock();
        });
        AddMenuItem(menu, "Alle Fenster schließen", () =>
        {
            foreach (NoxFloatingWindow w in _openWindows.Values.ToList()) CloseWindow(w);
        });
        menu.ShowAt((FrameworkElement)sender);
    }

    private void OnMenuAppsClick(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        foreach (NoxAppDescriptor app in NoxMaterialSystem.DefaultApps)
        {
            AddMenuItem(menu, app.DisplayName, () => LaunchDescriptor(app));
        }
        menu.ShowAt((FrameworkElement)sender);
    }

    private void OnMenuModeClick(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        AddMenuItem(menu, "Standard Mode (mit Windows-Taskleiste)", async () => { await _host.UpdateSettingsAsync(_host.Settings with { DesktopMode = NoxDesktopMode.Standard }); ApplyDesktopMode(NoxDesktopMode.Standard); });
        AddMenuItem(menu, "Immersive Desktop Mode (Vollbild)", async () => { await _host.UpdateSettingsAsync(_host.Settings with { DesktopMode = NoxDesktopMode.ImmersiveDesktop }); ApplyDesktopMode(NoxDesktopMode.ImmersiveDesktop); });
        AddMenuItem(menu, "Performance Mode (sparend)", async () => { await _host.UpdateSettingsAsync(NoxMaterialSystem.ApplyProfile(_host.Settings, NoxDesignProfile.Performance)); ApplyDesktopMode(NoxDesktopMode.Performance); });
        menu.Items.Add(new MenuFlyoutSeparator());
        AddMenuItem(menu, "Nox.Recovery starten", LaunchRecoveryTool);
        AddMenuItem(menu, "Nox vollständig beenden", SafeExitNox);
        menu.ShowAt((FrameworkElement)sender);
    }

    private static void AddMenuItem(MenuFlyout menu, string text, Action action)
    {
        var mi = new MenuFlyoutItem { Text = text };
        mi.Click += (_, _) => action();
        menu.Items.Add(mi);
    }

    private void HideAllOverlays()
    {
        ControlCenterPopover.Visibility = Visibility.Collapsed;
        NotificationPanel.Visibility = Visibility.Collapsed;
        SearchOverlay.Visibility = Visibility.Collapsed;
        RunOverlay.Visibility = Visibility.Collapsed;
        StartMenuOverlay.Visibility = Visibility.Collapsed;
        PowerCenterPopover.Visibility = Visibility.Collapsed;
        ModeCenterPopover.Visibility = Visibility.Collapsed;
        CalendarPopover.Visibility = Visibility.Collapsed;
        VoiceOverlay.Visibility = Visibility.Collapsed;
        MultitaskingOverlay.Visibility = Visibility.Collapsed;
        DesktopWidgetsPanel.Opacity = 1.0;
        DesktopIconsScroll.Opacity = 1.0;
    }

    // =========================================================================
    // V5.3: Nox Start Menu, Power Center, Mode Center & Calendar
    // =========================================================================

    public void ToggleStartMenu()
    {
        bool show = StartMenuOverlay.Visibility != Visibility.Visible;
        HideAllOverlays();
        if (!show) return;

        StartMenuModesBadge.Text = NoxModeCenter.GetActiveModesSummary(_host.Settings, _host.GamingMonitor.IsGamingModeActive);
        StartMenuSearchBox.Text = string.Empty;
        _startMenuShowAll = false;
        RenderStartMenuContent(string.Empty);
        StartMenuOverlay.Visibility = Visibility.Visible;
        StartMenuSearchBox.Focus(FocusState.Programmatic);
        NoxMotion2.AnimateOverlayPop(StartMenuPanel, ShouldAnimate());
    }

    private void RenderStartMenuContent(string query)
    {
        string q = query.Trim();
        bool showAll = _startMenuShowAll || !string.IsNullOrEmpty(q);
        StartMenuSectionHeader.Text = showAll ? "Alle Anwendungen" : "Angeheftet";
        StartMenuAllBtn.Content = _startMenuShowAll ? "Angeheftet" : "Alle Apps";
        StartMenuPinnedGrid.Visibility = showAll ? Visibility.Collapsed : Visibility.Visible;
        StartMenuAllAppsPanel.Visibility = showAll ? Visibility.Visible : Visibility.Collapsed;

        List<string> pinnedIds = _host.Settings.StartMenuPinnedAppIds;
        if (!showAll)
        {
            StartMenuPinnedGrid.Children.Clear();
            StartMenuPinnedGrid.ColumnDefinitions.Clear();
            StartMenuPinnedGrid.RowDefinitions.Clear();
            const int cols = 6;
            for (int c = 0; c < cols; c++) StartMenuPinnedGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            List<NoxAppDescriptor> pinned = pinnedIds
                .Select(id => NoxMaterialSystem.DefaultApps.FirstOrDefault(a => string.Equals(a.AppId, id, StringComparison.OrdinalIgnoreCase)))
                .Where(a => a is not null)
                .Cast<NoxAppDescriptor>()
                .ToList();
            int rows = Math.Max(1, (int)Math.Ceiling(pinned.Count / (double)cols));
            for (int r = 0; r < rows; r++) StartMenuPinnedGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (int i = 0; i < pinned.Count; i++)
            {
                NoxAppDescriptor app = pinned[i];
                var sp = new StackPanel { Spacing = 5, HorizontalAlignment = HorizontalAlignment.Center };
                sp.Children.Add(NoxIconFactory.CreateAppSquircle(app, 44));
                sp.Children.Add(new TextBlock { Text = app.ShortLabel, FontSize = 11, TextAlignment = TextAlignment.Center, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"], TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 86 });
                var btn = new Button
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(6, 8, 6, 8),
                    CornerRadius = new CornerRadius(14),
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    Content = sp
                };
                btn.Click += (_, _) => { HideAllOverlays(); LaunchDescriptor(app); };
                Grid.SetColumn(btn, i % cols);
                Grid.SetRow(btn, i / cols);
                StartMenuPinnedGrid.Children.Add(btn);
            }
        }
        else
        {
            StartMenuAllAppsPanel.Children.Clear();
            foreach (NoxAppDescriptor app in NoxMaterialSystem.DefaultApps)
            {
                if (!string.IsNullOrEmpty(q) && NoxSearchEngine.Score(q, app.DisplayName, app.ShortLabel, NoxSearchEngine.GetBilingualKeywords(app.AppId)) == 0) continue;
                bool isPinned = pinnedIds.Contains(app.AppId, StringComparer.OrdinalIgnoreCase);
                var row = new Grid { ColumnSpacing = 10 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var ic = NoxIconFactory.CreateAppSquircle(app, 26, showSpecular: false);
                var txt = new TextBlock { Text = app.DisplayName, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
                var pinBtn = new Button { Content = isPinned ? "★" : "☆", Padding = new Thickness(8, 2, 8, 2), FontSize = 11, Style = (Style)Application.Current.Resources["NoxPillButtonStyle"] };
                pinBtn.Click += async (_, _) =>
                {
                    List<string> next = _host.Settings.StartMenuPinnedAppIds.ToList();
                    if (isPinned) next.RemoveAll(x => string.Equals(x, app.AppId, StringComparison.OrdinalIgnoreCase));
                    else next.Add(app.AppId);
                    await _host.UpdateSettingsAsync(_host.Settings with { StartMenuPinnedAppIds = next });
                    RenderStartMenuContent(StartMenuSearchBox.Text);
                };
                Grid.SetColumn(ic, 0); Grid.SetColumn(txt, 1); Grid.SetColumn(pinBtn, 2);
                row.Children.Add(ic); row.Children.Add(txt); row.Children.Add(pinBtn);

                var openBtn = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 6, 10, 6), CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)), BorderThickness = new Thickness(0), Content = row };
                openBtn.Click += (_, _) => { HideAllOverlays(); LaunchDescriptor(app); };
                StartMenuAllAppsPanel.Children.Add(openBtn);
            }

            foreach (InstalledAppEntry winApp in _cachedInstalledApps.Where(w => string.IsNullOrEmpty(q) || w.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(40))
            {
                var btn = new Button
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(12, 6, 12, 6),
                    CornerRadius = new CornerRadius(9),
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    Content = new TextBlock { Text = $"{winApp.DisplayName}  ·  {winApp.Source}", FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis }
                };
                btn.Click += (_, _) => { HideAllOverlays(); if (!_host.ProcessLauncher.TryLaunchApp(winApp, out string err)) ShowToast(err); };
                StartMenuAllAppsPanel.Children.Add(btn);
            }
        }
    }

    private void TogglePowerCenter()
    {
        bool show = PowerCenterPopover.Visibility != Visibility.Visible;
        HideAllOverlays();
        if (!show) return;
        PowerHibernateBtn.IsEnabled = Nox.Platform.Windows.WindowsPowerActionsService.IsHibernateSupported();
        PowerCenterPopover.Visibility = Visibility.Visible;
        DesktopWidgetsPanel.Opacity = 0.14;
        NoxMotion2.AnimateOverlayPop(PowerCenterPopover, ShouldAnimate());
    }

    private void ToggleModeCenter()
    {
        bool show = ModeCenterPopover.Visibility != Visibility.Visible;
        HideAllOverlays();
        if (!show) return;

        _suppressModeToggles = true;
        ModeNightToggle.IsOn = _host.Settings.NightModeEnabled;
        ModeFocusToggle.IsOn = _host.Settings.FocusModeEnabled;
        ModeBatteryToggle.IsOn = _host.Settings.BatterySaverModeEnabled;
        ModeGamingToggle.IsOn = _host.GamingMonitor.IsGamingModeActive;
        ModeWinKeyToggle.IsOn = _host.Settings.CaptureWindowsKeyInImmersive;
        ModeCenterSummaryText.Text = NoxModeCenter.GetActiveModesSummary(_host.Settings, _host.GamingMonitor.IsGamingModeActive);
        _suppressModeToggles = false;

        ModeCenterPopover.Visibility = Visibility.Visible;
        NoxMotion2.AnimateOverlayPop(ModeCenterPopover, ShouldAnimate());
    }

    private void ToggleCalendar()
    {
        bool show = CalendarPopover.Visibility != Visibility.Visible;
        HideAllOverlays();
        if (!show) return;

        DateTime today = DateTime.Today;
        CalendarTitleText.Text = today.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("de-DE"));
        CalendarGrid.Children.Clear();
        CalendarGrid.ColumnDefinitions.Clear();
        CalendarGrid.RowDefinitions.Clear();
        for (int c = 0; c < 7; c++) CalendarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int r = 0; r < 7; r++) CalendarGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });

        string[] days = ["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"];
        for (int i = 0; i < 7; i++)
        {
            var hdr = new TextBlock { Text = days[i], FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] };
            Grid.SetColumn(hdr, i); Grid.SetRow(hdr, 0); CalendarGrid.Children.Add(hdr);
        }

        var first = new DateTime(today.Year, today.Month, 1);
        int offset = ((int)first.DayOfWeek + 6) % 7;
        int dim = DateTime.DaysInMonth(today.Year, today.Month);
        for (int d = 1; d <= dim; d++)
        {
            int idx = offset + d - 1;
            bool isToday = d == today.Day;
            var cell = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = isToday ? new SolidColorBrush(Color.FromArgb(140, 67, 140, 255)) : new SolidColorBrush(Colors.Transparent),
                Child = new TextBlock { Text = d.ToString(CultureInfo.InvariantCulture), FontSize = 11.5, FontWeight = isToday ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            Grid.SetColumn(cell, idx % 7); Grid.SetRow(cell, 1 + idx / 7);
            CalendarGrid.Children.Add(cell);
        }

        CalendarPopover.Visibility = Visibility.Visible;
        NoxMotion2.AnimateOverlayPop(CalendarPopover, ShouldAnimate());
    }

    private void OnToggleStartMenuClick(object sender, RoutedEventArgs e) => ToggleStartMenu();
    private void OnStartMenuBackdropTapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, StartMenuOverlay)) HideAllOverlays(); }
    private void OnStartMenuSearchChanged(object sender, TextChangedEventArgs e) => RenderStartMenuContent(StartMenuSearchBox.Text);
    private void OnStartMenuKeyDown(object sender, KeyRoutedEventArgs e) { if (e.Key == VirtualKey.Escape) { HideAllOverlays(); e.Handled = true; } }
    private void OnStartMenuAllToggleClick(object sender, RoutedEventArgs e) { _startMenuShowAll = !_startMenuShowAll; RenderStartMenuContent(StartMenuSearchBox.Text); }
    private void OnStartOpenSettingsClick(object sender, RoutedEventArgs e) { HideAllOverlays(); OpenAppWindow("settings"); }
    private void OnStartOpenModesClick(object sender, RoutedEventArgs e) => ToggleModeCenter();
    private void OnStartOpenAiClick(object sender, RoutedEventArgs e) { HideAllOverlays(); OpenAppWindow("intelligence"); }
    private void OnTogglePowerCenterClick(object sender, RoutedEventArgs e) => TogglePowerCenter();
    private void OnToggleModeCenterClick(object sender, RoutedEventArgs e) => ToggleModeCenter();
    private void OnToggleCalendarClick(object sender, RoutedEventArgs e) => ToggleCalendar();
    private void OnToggleVoiceOverlayClick(object sender, RoutedEventArgs e) => ToggleVoiceOverlay();
    private void OnCloseVoiceOverlayClick(object sender, RoutedEventArgs e) => HideAllOverlays();
    private void OnVoiceBackdropTapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, VoiceOverlay)) HideAllOverlays(); }
    private void OnVoiceStopSpeakClick(object sender, RoutedEventArgs e) { _host.VoiceRecognizer.Cancel(); _host.StopSpeaking(); }
    private void OnVoiceOpenPrivacyClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:privacy-speech", out _);

    public void ToggleVoiceOverlay()
    {
        bool show = VoiceOverlay.Visibility != Visibility.Visible;
        HideAllOverlays();
        if (!show) return;

        VoiceConfirmBanner.Visibility = Visibility.Collapsed;
        var voices = _host.VoiceSynthesizer.GetVoices();
        string voiceInfo = voices.Count > 0 ? $"{voices.Count} lokale Stimme(n)" : "keine lokale TTS-Stimme";
        VoiceModelTransparencyText.Text = $"{_host.Settings.PrivacyMode} · {voiceInfo} · Wake Word: AUS";
        OnHostVoiceStateChanged(_host.CurrentVoiceState, _host.WakeWordEngine.StatusMessage);
        VoiceOverlay.Visibility = Visibility.Visible;
        NoxMotion2.AnimateOverlayPop(VoicePanel, ShouldAnimate());
    }

    private void OnHostVoiceStateChanged(Nox.Contracts.Intelligence.NoxVoiceState state, string statusText)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            (string label, Color inner, Color outer) = state switch
            {
                Nox.Contracts.Intelligence.NoxVoiceState.Listening => ("Hört zu …", Color.FromArgb(220, 109, 220, 255), Color.FromArgb(130, 109, 220, 255)),
                Nox.Contracts.Intelligence.NoxVoiceState.Processing => ("Verarbeitet …", Color.FromArgb(220, 139, 117, 255), Color.FromArgb(130, 139, 117, 255)),
                Nox.Contracts.Intelligence.NoxVoiceState.Speaking => ("Spricht …", Color.FromArgb(220, 67, 140, 255), Color.FromArgb(130, 109, 220, 255)),
                Nox.Contracts.Intelligence.NoxVoiceState.Executing => ("Führt Aktion aus …", Color.FromArgb(220, 67, 140, 255), Color.FromArgb(110, 139, 117, 255)),
                Nox.Contracts.Intelligence.NoxVoiceState.ConfirmationRequired => ("Bestätigung nötig", Color.FromArgb(220, 245, 185, 66), Color.FromArgb(120, 245, 185, 66)),
                Nox.Contracts.Intelligence.NoxVoiceState.Error => ("Fehler", Color.FromArgb(220, 242, 116, 116), Color.FromArgb(120, 242, 116, 116)),
                Nox.Contracts.Intelligence.NoxVoiceState.Offline => ("Offline / Hinweis", Color.FromArgb(180, 137, 147, 163), Color.FromArgb(80, 137, 147, 163)),
                _ => ("Bereit", Color.FromArgb(190, 67, 140, 255), Color.FromArgb(85, 67, 140, 255))
            };
            VoiceStateBadgeText.Text = label;
            if (!string.IsNullOrWhiteSpace(statusText)) VoiceStatusDetailText.Text = statusText;
            VoiceSphereInner.Fill = new SolidColorBrush(inner);
            VoiceSphereOuter.Stroke = new SolidColorBrush(outer);
            BarVoiceIcon.Foreground = new SolidColorBrush(state == Nox.Contracts.Intelligence.NoxVoiceState.Listening
                ? Color.FromArgb(255, 109, 220, 255)
                : Color.FromArgb(216, 226, 232, 240));
        });
    }

    private async void OnVoicePushToTalkClick(object sender, RoutedEventArgs e)
    {
        if (_host.VoiceRecognizer.IsListening)
        {
            _host.VoiceRecognizer.Cancel();
            return;
        }

        VoiceConfirmBanner.Visibility = Visibility.Collapsed;
        VoiceReplyText.Text = string.Empty;
        VoiceTalkBtn.IsEnabled = false;
        _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Listening, "Mikrofon aktiv — sprich jetzt …");

        try
        {
            var res = await _host.VoiceRecognizer.RecognizeOnceAsync(_host.Settings.VoiceLanguage, TimeSpan.FromSeconds(8));
            if (!res.Succeeded || string.IsNullOrWhiteSpace(res.Text))
            {
                _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Offline, res.Message);
                VoiceTranscriptText.Text = res.Message;
                return;
            }

            VoiceTranscriptText.Text = $"Du: „{res.Text}“";
            var decision = Nox.Intelligence.NoxVoiceConversationRouter.Route(res.Text);

            if (decision.Kind == Nox.Intelligence.VoiceCommandActionKind.RequireConfirmation)
            {
                _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.ConfirmationRequired, "Sicherheitsprüfung ausgelöst.");
                VoiceConfirmText.Text = decision.ConfirmationReason;
                VoiceConfirmBanner.Visibility = Visibility.Visible;
                return;
            }

            if (decision.Kind == Nox.Intelligence.VoiceCommandActionKind.StopAllAgents)
            {
                _host.AgentSupervisor.StopAllAgents();
                foreach (var client in _host.ActiveMcpClients.Values) client.Disconnect();
                VoiceReplyText.Text = "Globaler Agenten-Stopp ausgelöst.";
                _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Idle, "Alle Agenten gestoppt.");
                return;
            }

            if (decision.Kind == Nox.Intelligence.VoiceCommandActionKind.OpenAgentsWorkspace)
            {
                HideAllOverlays();
                OpenAppWindow("agents");
                return;
            }

            if (decision.Kind == Nox.Intelligence.VoiceCommandActionKind.EnableGamingMode)
            {
                _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Executing, "Aktiviere Gaming-Modus …");
                await _host.UpdateSettingsAsync(_host.GamingMonitor.ActivateGamingMode(_host.Settings));
                VoiceReplyText.Text = "Gaming-Modus aktiviert.";
                await _host.SpeakReplyAsync("Gaming-Modus wurde aktiviert.");
                return;
            }

            if (decision.Kind == Nox.Intelligence.VoiceCommandActionKind.EnableNightMode)
            {
                _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Executing, "Aktiviere Nachtmodus …");
                await _host.UpdateSettingsAsync(_host.Settings with { NightModeEnabled = true });
                VoiceReplyText.Text = "Nachtmodus aktiviert.";
                await _host.SpeakReplyAsync("Nachtmodus wurde aktiviert.");
                return;
            }

            if (decision.Kind == Nox.Intelligence.VoiceCommandActionKind.OpenApp)
            {
                _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Executing, $"Starte „{decision.Argument}“ …");
                var route = NoxAppRouter.RouteInput(decision.Argument, _host.Settings.FileAssociations);
                HandleRouteDecision(route);
                VoiceReplyText.Text = $"Anfrage an Application Router übergeben: {decision.Argument}.";
                _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Idle, "Ausgeführt.");
                return;
            }

            if (decision.Kind == Nox.Intelligence.VoiceCommandActionKind.CreateTask)
            {
                var now = DateTimeOffset.UtcNow;
                await _host.MemoryStore.UpsertTaskAsync(new Nox.Contracts.Memory.NoxTaskItem(
                    Guid.NewGuid().ToString("N")[..12], decision.Argument, "Per Sprache angelegt",
                    _host.Settings.ActiveProjectId, Nox.Contracts.Memory.NoxTaskPriority.Normal,
                    now.AddHours(1), Nox.Contracts.Memory.NoxTaskRecurrence.None, false, now, now, IsReminder: true));
                VoiceReplyText.Text = "Aufgabe/Erinnerung wurde lokal angelegt (+1 Stunde).";
                _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Idle, "Aufgabe gespeichert.");
                return;
            }

            _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Processing, "Nox verarbeitet deine Frage …");
            var turn = await _host.Assistant.AskAsync(res.Text, [], _host.Settings, isUntrustedOrigin: true, untrustedSourceLabel: "Spracheingabe");
            VoiceReplyText.Text = turn.ResponseText.Length > 420 ? turn.ResponseText[..420] + "…" : turn.ResponseText;
            if (_host.Settings.VoiceAutoSpeakReplies)
            {
                await _host.SpeakReplyAsync(turn.ResponseText);
            }
            else
            {
                _host.SetVoiceState(Nox.Contracts.Intelligence.NoxVoiceState.Idle, "Antwort bereit.");
            }
        }
        finally
        {
            VoiceTalkBtn.IsEnabled = true;
        }
    }

    private async Task CheckProactiveRemindersOnStartupAsync()
    {
        try
        {
            var tasks = await _host.MemoryStore.GetTasksAsync(includeCompleted: false);
            var due = Nox.Intelligence.NoxTaskEngine.GetDueReminders(tasks, DateTimeOffset.UtcNow);
            var hints = _host.ProactiveEngine.Evaluate(
                _host.Settings.ProactiveAssistantEnabled,
                _host.Settings.DoNotDisturb,
                _host.GamingMonitor.IsGamingModeActive,
                _host.Settings.FocusModeEnabled,
                DateTime.Now.Hour,
                _host.Settings.QuietHoursStartHour,
                _host.Settings.QuietHoursEndHour,
                batteryPercent: null,
                isCharging: true,
                cpuPercent: 0,
                due,
                DateTimeOffset.UtcNow);

            foreach (var h in hints)
            {
                _host.Notifications.Push(h.Title, h.Message, Nox.Contracts.Events.NotificationSeverity.Info, "Nox.Proactive");
            }
        }
        catch { }
    }
    private void OnOpenWindowsNightLightFallbackClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:nightlight", out _);

    private void OnPowerRestartNoxClick(object sender, RoutedEventArgs e)
    {
        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = exePath, UseShellExecute = true });
            }
        }
        catch { }
        SafeExitNox();
    }

    private void OnPowerExitNoxClick(object sender, RoutedEventArgs e) => SafeExitNox();
    private void OnPowerLockClick(object sender, RoutedEventArgs e) { HideAllOverlays(); Nox.Platform.Windows.WindowsPowerActionsService.TryLockWorkstation(out string m); ShowToast(m); }
    private void OnPowerSleepClick(object sender, RoutedEventArgs e) { HideAllOverlays(); Nox.Platform.Windows.WindowsPowerActionsService.TrySleep(out string m); ShowToast(m); }
    private void OnPowerHibernateClick(object sender, RoutedEventArgs e) { HideAllOverlays(); Nox.Platform.Windows.WindowsPowerActionsService.TryHibernate(out string m); ShowToast(m); }
    private void OnPowerDisplayOffClick(object sender, RoutedEventArgs e) { HideAllOverlays(); Nox.Platform.Windows.WindowsPowerActionsService.TurnOffDisplay(); }

    private async void OnPowerLogOffClick(object sender, RoutedEventArgs e) =>
        await ConfirmSystemPowerAsync("Windows abmelden?", "Offene Programme werden regulär geschlossen (kein erzwungener Datenverlust).", () => Nox.Platform.Windows.WindowsPowerActionsService.TryLogOff(out string m) ? m : "Abmeldung fehlgeschlagen.");

    private async void OnPowerRestartWinClick(object sender, RoutedEventArgs e) =>
        await ConfirmSystemPowerAsync("Windows neu starten?", "Regulärer Neustart in 10 Sekunden (abbrechbar per ‚shutdown /a‘).", () => Nox.Platform.Windows.WindowsPowerActionsService.TryRestartGraceful(out string m) ? m : "Neustart fehlgeschlagen.");

    private async void OnPowerShutdownWinClick(object sender, RoutedEventArgs e) =>
        await ConfirmSystemPowerAsync("Computer herunterfahren?", "Reguläres Herunterfahren in 10 Sekunden (abbrechbar per ‚shutdown /a‘).", () => Nox.Platform.Windows.WindowsPowerActionsService.TryShutdownGraceful(out string m) ? m : "Herunterfahren fehlgeschlagen.");

    private async Task ConfirmSystemPowerAsync(string title, string body, Func<string> action)
    {
        HideAllOverlays();
        var dlg = new ContentDialog
        {
            Title = title,
            Content = body,
            PrimaryButtonText = "Bestätigen",
            CloseButtonText = "Abbrechen",
            XamlRoot = RootGrid.XamlRoot
        };
        if (await dlg.ShowAsync() == ContentDialogResult.Primary)
        {
            ShowToast(action());
        }
    }

    private async void OnModeNightToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressModeToggles) return;
        _manualNightOverride = true;
        await _host.UpdateSettingsAsync(_host.Settings with { NightModeEnabled = ModeNightToggle.IsOn });
        ModeCenterSummaryText.Text = NoxModeCenter.GetActiveModesSummary(_host.Settings, _host.GamingMonitor.IsGamingModeActive);
    }

    private async void OnModeFocusToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressModeToggles) return;
        await _host.UpdateSettingsAsync(_host.Settings with { FocusModeEnabled = ModeFocusToggle.IsOn, DoNotDisturb = ModeFocusToggle.IsOn });
        ModeCenterSummaryText.Text = NoxModeCenter.GetActiveModesSummary(_host.Settings, _host.GamingMonitor.IsGamingModeActive);
    }

    private async void OnModeBatteryToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressModeToggles) return;
        _manualBatteryOverride = true;
        await _host.UpdateSettingsAsync(_host.Settings with { BatterySaverModeEnabled = ModeBatteryToggle.IsOn, PerformanceProfile = ModeBatteryToggle.IsOn ? NoxPerformanceProfile.Eco : NoxPerformanceProfile.Balanced });
        ModeCenterSummaryText.Text = NoxModeCenter.GetActiveModesSummary(_host.Settings, _host.GamingMonitor.IsGamingModeActive);
    }

    private async void OnModeGamingToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressModeToggles) return;
        if (ModeGamingToggle.IsOn) await _host.UpdateSettingsAsync(_host.GamingMonitor.ActivateGamingMode(_host.Settings));
        else await _host.UpdateSettingsAsync(_host.GamingMonitor.DeactivateGamingMode(_host.Settings));
        ModeCenterSummaryText.Text = NoxModeCenter.GetActiveModesSummary(_host.Settings, _host.GamingMonitor.IsGamingModeActive);
    }

    private async void OnModeWinKeyToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressModeToggles) return;
        await _host.UpdateSettingsAsync(_host.Settings with { CaptureWindowsKeyInImmersive = ModeWinKeyToggle.IsOn });
    }

    public void ShowRunOverlay()
    {
        bool show = RunOverlay.Visibility != Visibility.Visible;
        HideAllOverlays();
        if (!show) return;
        RunOverlay.Visibility = Visibility.Visible;
        DesktopWidgetsPanel.Opacity = 0.22;
        RunInputBox.Text = string.Empty;
        RunInputBox.Focus(FocusState.Programmatic);
        NoxMotion2.AnimateOverlayPop(RunDialog, ShouldAnimate());
    }

    private void ExecuteRunCommand()
    {
        string raw = RunInputBox.Text?.Trim() ?? string.Empty;
        HideAllOverlays();
        if (string.IsNullOrEmpty(raw)) return;
        NoxRouteDecision decision = NoxAppRouter.RouteInput(raw, _host.Settings.FileAssociations);
        ShowToast(decision.Reason);
        HandleRouteDecision(decision);
    }

    private void OnRunBackdropTapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, RunOverlay)) HideAllOverlays();
    }

    private void OnRunInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) { ExecuteRunCommand(); e.Handled = true; }
        else if (e.Key == VirtualKey.Escape) { HideAllOverlays(); e.Handled = true; }
    }

    private void OnCloseRunClick(object sender, RoutedEventArgs e) => HideAllOverlays();
    private void OnExecuteRunClick(object sender, RoutedEventArgs e) => ExecuteRunCommand();

    private void ToggleNotifications()
    {
        bool show = NotificationPanel.Visibility != Visibility.Visible;
        HideAllOverlays();
        if (!show) return;
        RenderNotifications();
        NotificationPanel.Visibility = Visibility.Visible;
        DesktopWidgetsPanel.Opacity = 0.14;
        NoxMotion2.AnimateOverlayPop(NotificationPanel, ShouldAnimate());
    }

    public void ReturnToWindowsSafely()
    {
        if (_appWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen)
        {
            _appWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
        }

        if (_appWindow.Presenter is OverlappedPresenter p)
        {
            p.Minimize();
        }

        ShowToast("Sicher zurück bei Windows. (Tray oder Strg+Alt+Leertaste zum Öffnen)");
    }

    public void RestoreWindow()
    {
        if (_host.Settings.DesktopMode == NoxDesktopMode.ImmersiveDesktop)
        {
            _appWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
        else if (_appWindow.Presenter is OverlappedPresenter p)
        {
            p.Restore();
        }

        Activate();
    }

    public void LaunchRecoveryTool()
    {
        if (!NoxAppHost.TryStartRecoveryTool(out string err)) ShowToast(err);
    }

    public void SafeExitNox()
    {
        if (_exitingCleanly) return;
        _exitingCleanly = true;
        _host.Logger.LogInformation("Nox wird sauber beendet.");
        _statusTimer.Stop();
        _toastTimer.Stop();
        _saveBoundsTimer.Stop();
        try { _winKeyInterceptor?.Dispose(); } catch { }
        foreach (UIElement view in _viewCache.Values)
        {
            if (view is IDisposable d) { try { d.Dispose(); } catch { } }
        }
        _glassController.Dispose();
        _host.Dispose();
        if (Application.Current is App app) app.ReleaseMutex();
        Close();
        Application.Current.Exit();
    }

    private async Task RefreshLiveTelemetryAndGamingAsync()
    {
        try
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(_host.Settings.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en-US" : "de-DE");
            DateTime now = DateTime.Now;
            BarClockText.Text = now.ToString("ddd, dd. MMM  HH:mm", culture);
            DesktopHeroClock.Text = now.ToString("HH:mm", culture);
            DesktopHeroDate.Text = now.ToString("dddd, dd. MMMM", culture);
            string ownerName = string.IsNullOrWhiteSpace(_host.Settings.UserProfile?.DisplayName)
                ? NoxConstants.OwnerDisplayName
                : _host.Settings.UserProfile.DisplayName;
            DesktopGreetingText.Text = $"{NoxLocalization.GetGreeting(now, _host.Settings.Language)}, {ownerName}";

            SystemTelemetrySnapshot snap = await _host.HardwareMonitor.CaptureSnapshotAsync();
            BarTelemetryText.Text = string.Create(culture, $"CPU {snap.Cpu.UsagePercent:0}% · RAM {snap.Memory.UsagePercent:0}%");
            BarBatteryText.Text = snap.Battery.HasBattery ? string.Create(culture, $"{snap.Battery.ChargePercent}%") : "AC";

            WidgetCpuText.Text = string.Create(culture, $"{snap.Cpu.UsagePercent:0}%");
            WidgetRamText.Text = string.Create(culture, $"{snap.Memory.UsagePercent:0}%");
            WidgetBatteryText.Text = snap.Battery.HasBattery ? string.Create(culture, $"{snap.Battery.ChargePercent}%") : "AC";

            if (_viewCache.TryGetValue("Home", out UIElement? hvEl) && hvEl is HomeView hv) hv.UpdateTelemetry(snap);
            if (_viewCache.TryGetValue("Gaming", out UIElement? gvEl) && gvEl is GamingView gv) gv.UpdateTelemetry(snap);

            // Regelbasierte Modusautomatisierung (mit Hysterese & manueller Übersteuerung)
            NoxModeEvaluation eval = NoxModeCenter.EvaluateRules(
                _host.Settings, now.Hour, snap.Battery.HasBattery, snap.Battery.ChargePercent,
                snap.Battery.IsOnAcPower, _manualBatteryOverride, _manualNightOverride);
            if (eval.SuggestBatterySaver || eval.SuggestBatteryRestore || eval.SuggestNightMode || eval.SuggestNightRestore)
            {
                NoxSettingsModel next = _host.Settings with
                {
                    BatterySaverModeEnabled = eval.SuggestBatterySaver ? true : eval.SuggestBatteryRestore ? false : _host.Settings.BatterySaverModeEnabled,
                    NightModeEnabled = eval.SuggestNightMode ? true : eval.SuggestNightRestore ? false : _host.Settings.NightModeEnabled
                };
                await _host.UpdateSettingsAsync(next);
                if (eval.RecommendationMessage is not null) ShowToast(eval.RecommendationMessage);
            }

            await _host.GamingMonitor.PollAsync(_host.Settings.GameProfiles);
        }
        catch { }
    }

    private void OnQuickPromptRequested(string prompt, bool isUntrusted, string sourceLabel)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            BarAiPulsePill.Visibility = Visibility.Visible;
            OpenAppWindow("intelligence");
            BarAiPulsePill.Visibility = Visibility.Collapsed;
        });
    }

    private void OnDesktopPromptKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) SendDesktopPrompt();
    }

    private void OnDesktopPromptSendClick(object sender, RoutedEventArgs e) => SendDesktopPrompt();

    private void SendDesktopPrompt()
    {
        string text = DesktopQuickPromptBox.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;
        DesktopQuickPromptBox.Text = string.Empty;
        _host.RequestQuickPrompt(text);
    }

    private void OnGameDetected(GameProfile profile, RunningProcessInfo proc)
    {
        DispatcherQueue.TryEnqueue(async () =>
        {
            _host.Notifications.Push("Spiel erkannt", $"{profile.DisplayName} (PID {proc.ProcessId}) läuft.", NotificationSeverity.Gaming, "Nox.Gaming", "Gaming");
            if (profile.AutoEnableGamingMode)
            {
                await _host.UpdateSettingsAsync(_host.GamingMonitor.ActivateGamingMode(_host.Settings));
                return;
            }
            _pendingDetectedGame = profile;
            GameDetectedText.Text = $"{profile.DisplayName} erkannt. Nox Gaming-Modus aktivieren?";
            GameDetectedBanner.Visibility = Visibility.Visible;
        });
    }

    private void OnGameExited(GameSessionSnapshot ended)
    {
        DispatcherQueue.TryEnqueue(async () =>
        {
            GameDetectedBanner.Visibility = Visibility.Collapsed;
            _pendingDetectedGame = null;
            if (_host.GamingMonitor.IsGamingModeActive)
            {
                await _host.UpdateSettingsAsync(_host.GamingMonitor.DeactivateGamingMode(_host.Settings));
                ShowToast("Spiel beendet — Einstellungen wiederhergestellt.");
            }
        });
    }

    private void RenderNotifications()
    {
        UnreadBadgeText.Text = _host.Notifications.UnreadCount.ToString(CultureInfo.InvariantCulture);
        NotificationsListPanel.Children.Clear();
        IReadOnlyList<NoxNotification> list = _host.Notifications.GetAll();
        if (list.Count == 0)
        {
            NotificationsListPanel.Children.Add(new TextBlock { Text = "Keine Benachrichtigungen.", FontSize = 12, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] });
            return;
        }

        foreach (NoxNotification n in list)
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 8, 12, 8),
                Background = new SolidColorBrush(Color.FromArgb(n.IsRead ? (byte)90 : (byte)155, 22, 26, 38)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            var sp = new StackPanel { Spacing = 2 };
            sp.Children.Add(new TextBlock { Text = $"{n.Title} · {n.TimestampUtc.ToLocalTime():HH:mm}", FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxIceBlueBrush"] });
            sp.Children.Add(new TextBlock { Text = n.Message, FontSize = 11, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"] });
            card.Child = sp;
            NotificationsListPanel.Children.Add(card);
        }
    }

    private bool ShouldAnimate() =>
        !_host.Settings.ReducedMotion
        && _host.Settings.DesktopMode != NoxDesktopMode.Performance
        && AdaptivePerformanceProfiles.GetSpec(_host.Settings.PerformanceProfile).EnableAnimations;

    private void OnSettingsChanged(NoxSettingsModel next) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            ApplyVisualSettings(next);
            if (_viewCache.TryGetValue("Settings", out UIElement? s) && s is SettingsView sv) sv.Refresh();
        });

    private void ShowToast(string message) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_host.Settings.DoNotDisturb || !_host.Settings.NotificationsEnabled) return;
            ToastText.Text = message;
            ToastBanner.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
            Nox.Platform.Windows.WindowsSoundService.Play(Nox.Platform.Windows.NoxSoundCue.Notification, _host.Settings.SoundEffectsEnabled);
        });

    private async void OnAcceptGamingBannerClick(object sender, RoutedEventArgs e)
    {
        GameDetectedBanner.Visibility = Visibility.Collapsed;
        await _host.UpdateSettingsAsync(_host.GamingMonitor.ActivateGamingMode(_host.Settings));
    }

    private async void OnAlwaysGamingBannerClick(object sender, RoutedEventArgs e)
    {
        if (_pendingDetectedGame is GameProfile target)
        {
            List<GameProfile> updated = _host.Settings.GameProfiles.Select(p => p.Id == target.Id ? p with { AutoEnableGamingMode = true } : p).ToList();
            await _host.UpdateSettingsAsync(_host.GamingMonitor.ActivateGamingMode(_host.Settings with { GameProfiles = updated }));
        }
        GameDetectedBanner.Visibility = Visibility.Collapsed;
    }

    private void OnIgnoreGamingBannerClick(object sender, RoutedEventArgs e)
    {
        if (_pendingDetectedGame is GameProfile target) _host.GamingMonitor.IgnoreProfileForCurrentSession(target.Id);
        GameDetectedBanner.Visibility = Visibility.Collapsed;
    }

    private void OnPulseWidgetTapped(object sender, TappedRoutedEventArgs e) => OpenAppWindow("home");
    private void OnToggleSearchClick(object sender, RoutedEventArgs e) => ShowSearchOverlay();
    private void OnToggleMultitaskingClick(object sender, RoutedEventArgs e) => ToggleMultitaskingOverlay();
    private void OnCloseMultitaskingClick(object sender, RoutedEventArgs e) => HideAllOverlays();
    private void OnToggleControlPopoverClick(object sender, RoutedEventArgs e) => ToggleControlCenterPopover();
    private void OnToggleNotificationsClick(object sender, RoutedEventArgs e) => ToggleNotifications();
    private void OnMarkAllReadClick(object sender, RoutedEventArgs e) => _host.Notifications.MarkAllRead();
    private void OnClearNotificationsClick(object sender, RoutedEventArgs e) => _host.Notifications.Clear();
    private void OnBackToWindowsClick(object sender, RoutedEventArgs e) => ReturnToWindowsSafely();

    private void OnShortcutSearch(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { ShowSearchOverlay(); args.Handled = true; }
    private void OnShortcutMultitasking(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { ToggleMultitaskingOverlay(); args.Handled = true; }
    private void OnShortcutBrowser(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { OpenAppWindow("browser"); args.Handled = true; }
    private void OnShortcutEscape(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { HideAllOverlays(); args.Handled = true; }

    private void OnShortcutView(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        string? id = sender.Key switch
        {
            VirtualKey.Number1 => "home",
            VirtualKey.Number2 => "launcher",
            VirtualKey.Number3 => "browser",
            VirtualKey.Number4 => "intelligence",
            VirtualKey.Number5 => "gaming",
            VirtualKey.Number6 => "memory",
            VirtualKey.Number7 => "settings",
            VirtualKey.Number8 => "notes",
            _ => null
        };
        if (id is not null) { OpenAppWindow(id); args.Handled = true; }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (!_exitingCleanly) SafeExitNox();
    }
}
