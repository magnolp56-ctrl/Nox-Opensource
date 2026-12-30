using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Contracts.Platform;
using Nox.Core;
using Nox.Desktop.Services;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class SettingsView : UserControl
{
    private static readonly (string Key, string Label)[] Categories =
    [
        ("general", "Allgemein"),
        ("network", "Netzwerk & Internet"),
        ("appearance", "Erscheinungsbild"),
        ("animations", "Animationen"),
        ("desktop", "Desktop"),
        ("dock", "Dock"),
        ("shortcuts", "Tastenkürzel"),
        ("associations", "Dateizuordnungen"),
        ("apps", "Anwendungen"),
        ("assistant", "Assistenz & Sprache"),
        ("ai", "KI"),
        ("providers", "API-Anbieter"),
        ("language", "Sprache"),
        ("privacy", "Datenschutz"),
        ("security", "Sicherheit"),
        ("gaming", "Gaming"),
        ("performance", "Performance"),
        ("devices", "Geräte"),
        ("developer", "Entwickler"),
        ("updates", "Updates"),
        ("recovery", "Wiederherstellung"),
        ("about", "Über Nox")
    ];

    private readonly NoxAppHost _host;
    private readonly MainWindow _window;
    private string _activeCategory = "general";
    private string _categoryFilter = string.Empty;

    public SettingsView(NoxAppHost host, MainWindow window)
    {
        InitializeComponent();
        _host = host;
        _window = window;
        Refresh();
    }

    public void Refresh()
    {
        RenderSidebar();
        RenderCategory(_activeCategory);
    }

    private void OnCategorySearchChanged(object sender, TextChangedEventArgs e)
    {
        _categoryFilter = CategorySearchBox.Text?.Trim() ?? string.Empty;
        RenderSidebar();
    }

    private void RenderSidebar()
    {
        CategoriesPanel.Children.Clear();
        IEnumerable<(string Key, string Label)> filtered = string.IsNullOrEmpty(_categoryFilter)
            ? Categories
            : Categories.Where(c => c.Label.Contains(_categoryFilter, StringComparison.OrdinalIgnoreCase)
                                    || c.Key.Contains(_categoryFilter, StringComparison.OrdinalIgnoreCase));

        foreach (var (key, label) in filtered)
        {
            bool active = string.Equals(key, _activeCategory, StringComparison.Ordinal);
            var btn = new Button
            {
                Content = label,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 7, 12, 7),
                CornerRadius = new CornerRadius(10),
                FontSize = 13,
                Background = active
                    ? new SolidColorBrush(Color.FromArgb(65, 149, 107, 255))
                    : new SolidColorBrush(Colors.Transparent),
                BorderBrush = active
                    ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"]
                    : new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(1),
                Foreground = active
                    ? (Brush)Application.Current.Resources["NoxTextPrimaryBrush"]
                    : (Brush)Application.Current.Resources["NoxTextSecondaryBrush"]
            };
            btn.Click += (_, _) =>
            {
                _activeCategory = key;
                Refresh();
            };
            CategoriesPanel.Children.Add(btn);
        }
    }

    private void RenderCategory(string key)
    {
        SettingsContentPanel.Children.Clear();
        string title = Categories.FirstOrDefault(c => c.Key == key).Label ?? "Einstellungen";
        SettingsContentPanel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"]
        });

        switch (key)
        {
            case "general":
                AddInfo("Nox ist eine KI-native Systemumgebung auf Windows 11 Home/Pro. Windows Explorer und Systemdienste bleiben unangetastet.");
                AddToggle("Benachrichtigungen anzeigen", _host.Settings.NotificationsEnabled, async v => await _host.UpdateSettingsAsync(_host.Settings with { NotificationsEnabled = v }));
                AddToggle("Nicht stören (Toast-Banner pausieren, Verlauf bleibt erhalten)", _host.Settings.DoNotDisturb, async v => await _host.UpdateSettingsAsync(_host.Settings with { DoNotDisturb = v }));
                AddToggle("Dezente Nox-Systemklänge (native Windows-Klänge, Standard: AUS)", _host.Settings.SoundEffectsEnabled, async v =>
                {
                    await _host.UpdateSettingsAsync(_host.Settings with { SoundEffectsEnabled = v });
                    if (v) Nox.Platform.Windows.WindowsSoundService.Play(Nox.Platform.Windows.NoxSoundCue.Confirm, true);
                });
                AddToggle("Autostart mit Windows (Testphase: standardmäßig AUS)", _host.AutostartService.IsEnabled(), async desired =>
                {
                    if (_host.AutostartService.TrySetEnabled(desired, Environment.ProcessPath ?? string.Empty, out string err))
                    {
                        await _host.UpdateSettingsAsync(_host.Settings with { AutostartEnabled = desired });
                        _host.ShowToast(desired ? "Autostart aktiviert." : "Autostart deaktiviert.");
                    }
                    else
                    {
                        _host.ShowToast(err);
                    }
                    Refresh();
                });
                AddActionButton("Nox Notes (SDK V1 Beispiel-App) starten", () =>
                {
                    if (!NoxAppHost.TryStartNoxNotesApp(out string err)) _host.ShowToast(err);
                });
                AddActionButton("Nox System Monitor öffnen", () => _host.RequestNavigate(NoxViewKind.SystemMonitor));
                break;

            case "network":
                AddInfo("Echte Netzwerkadapter und IP-Informationen (über dokumentierte Windows/.NET-APIs):");
                foreach (var ad in Nox.Platform.Windows.WindowsNetworkDiagnostics.GetAdapters().Take(6))
                {
                    AddInfo($"• {ad.Name} ({ad.Type}) — {ad.Status} · {ad.SpeedLabel}\n  IPv4: {ad.IPv4Address} · Gateway: {ad.GatewayAddress}");
                }
                AddActionButton("Netzwerkdiagnose ausführen (Ping + DNS)", async () =>
                {
                    string res = await Nox.Platform.Windows.WindowsNetworkDiagnostics.RunQuickDiagnosticAsync();
                    _host.ShowToast(res);
                });
                AddActionButton("Fallback: Windows Netzwerk-Einstellungen", () => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:network", out _));
                break;

            case "shortcuts":
                AddToggle("Physische Windows-Taste → Nox Start Menu (nur im Vordergrund, kein Keylogger)", _host.Settings.CaptureWindowsKeyInImmersive, async v =>
                {
                    await _host.UpdateSettingsAsync(_host.Settings with { CaptureWindowsKeyInImmersive = v });
                    _host.ShowToast(v ? "Windows-Taste öffnet Nox Start Menu (Win+L bleibt nativ)." : "Windows-Taste vollständig an Windows übergeben.");
                });
                AddRowButtons("Shortcut-Profil", Enum.GetNames<NoxShortcutProfile>(), _host.Settings.ShortcutProfile.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxShortcutProfile prof))
                    {
                        var bindings = NoxShortcutRegistry.GetProfileBindings(prof);
                        await _host.UpdateSettingsAsync(_host.Settings with { ShortcutProfile = prof, CustomShortcuts = bindings });
                        _host.ShowToast($"Shortcut-Profil: {prof}");
                        Refresh();
                    }
                });
                var conflicts = NoxShortcutRegistry.DetectConflicts(_host.Settings.CustomShortcuts);
                AddInfo(conflicts.Count == 0
                    ? "Konflikterkennung: Keine Doppelbelegungen oder geschützten Kollisionen."
                    : "Konflikte erkannt:\n" + string.Join("\n", conflicts.Select(c => "• " + c.Message)));
                AddInfo($"Aktive Win32-Registrierungen (RegisterHotKey ohne Hook; nur die optionale Solo-Windows-Taste nutzt separat einen foreground-begrenzten WH_KEYBOARD_LL-Hook ohne Logging):\n" +
                    $"• Notfall ({NoxConstants.EmergencyExitHotkeyDisplay}): {(_host.ShellHost.EmergencyHotkeyRegistered ? "Aktiv" : "Konflikt")}\n" +
                    $"• Notfall-Alternativ ({NoxConstants.EmergencyExitAltHotkeyDisplay}): {(_host.ShellHost.EmergencyAltHotkeyRegistered ? "Aktiv" : "Konflikt")}\n" +
                    $"• Suche (Alt+Leertaste): {(_host.ShellHost.SearchHotkeyRegistered ? "Aktiv" : "Belegt")}\n" +
                    $"• Ausführen (Strg+Alt+R): {(_host.ShellHost.RunHotkeyRegistered ? "Aktiv" : "Belegt")}\n" +
                    $"• Explorer (Strg+Alt+E): {(_host.ShellHost.ExplorerHotkeyRegistered ? "Aktiv" : "Belegt")}\n" +
                    $"• Settings (Strg+Alt+I): {(_host.ShellHost.SettingsHotkeyRegistered ? "Aktiv" : "Belegt")}\n" +
                    $"• Terminal (Strg+Alt+T): {(_host.ShellHost.TerminalHotkeyRegistered ? "Aktiv" : "Belegt")}\n" +
                    $"• System Monitor (Strg+Alt+M): {(_host.ShellHost.MonitorHotkeyRegistered ? "Aktiv" : "Belegt")}");
                AddActionButton("Shortcut-Profil exportieren (JSON nach %LocalAppData%\\Nox\\config)", () =>
                {
                    string outPath = Path.Combine(_host.Paths.ConfigDirectory, "shortcuts-export.json");
                    File.WriteAllText(outPath, NoxShortcutRegistry.ExportBindingsJson(_host.Settings.CustomShortcuts));
                    _host.ShowToast($"Exportiert: {outPath}");
                });
                AddInfo("Hinweis zu Windows-Tasten: Strg+Alt+Entf, Win+L und Strg+Umschalt+Esc bleiben jederzeit von Windows geschützt. Win+E/I/S/A/N/D/Tab/R sind systemreserviert — daher nutzt Nox standardmäßig konfliktsichere Strg+Alt-Alternativen.");
                foreach (Nox.Contracts.Sdk.NoxShortcutBinding b in _host.Settings.CustomShortcuts.Take(14))
                {
                    AddInfo($"• {b.DisplayName}: {b.Gesture} ({(b.IsReservedOsProtected ? "Systemgeschützt" : b.Enabled ? "Aktiv" : "Deaktiviert")})");
                }
                break;

            case "associations":
                AddInfo("Interne Nox-Dateizuordnungen (getrennt von systemweiten Windows-Standardprogrammen — keine Registry-Hacks):");
                foreach (Nox.Contracts.Sdk.NoxFileAssociation assoc in _host.Settings.FileAssociations.ToList())
                {
                    AddRowButtons($"{assoc.DisplayLabel} ({assoc.Pattern})", NoxFileAssociationRegistry.AvailableTargetAppIds.ToArray(), assoc.TargetAppId, async targetApp =>
                    {
                        var updated = _host.Settings.FileAssociations
                            .Select(a => a.Pattern == assoc.Pattern ? a with { TargetAppId = targetApp } : a)
                            .ToList();
                        await _host.UpdateSettingsAsync(_host.Settings with { FileAssociations = updated });
                        _host.ShowToast($"{assoc.Pattern} → {targetApp}");
                        Refresh();
                    });
                }
                AddActionButton("Standard-Zuordnungen wiederherstellen", async () =>
                {
                    await _host.UpdateSettingsAsync(_host.Settings with { FileAssociations = NoxFileAssociationRegistry.CreateDefaults() });
                    Refresh();
                });
                break;

            case "apps":
                AddInfo("Verwalte integrierte Nox-Systemanwendungen und installierte Windows-Programme zentral im Nox App-Manager.");
                AddActionButton("Nox App-Manager öffnen", () => _host.RequestNavigate(NoxViewKind.AppManager));
                AddActionButton("Fallback: Windows Standard-Apps", () => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:defaultapps", out _));
                break;

            case "appearance":
                AddInfo($"Aktives Material: {_window.ActiveMaterialDescription}");
                AddTextInput("App-/Markenname (live änderbar, Standard: Nox)", _host.Settings.BrandName, "Nox", async val =>
                {
                    string nextName = string.IsNullOrWhiteSpace(val) ? NoxConstants.ProductName : val.Trim();
                    await _host.UpdateSettingsAsync(_host.Settings with { BrandName = nextName });
                    _host.ShowToast($"Name aktualisiert: {nextName}");
                    Refresh();
                });
                AddTextInput("Tagline / Untertitel", _host.Settings.BrandTagline, NoxConstants.Tagline, async val =>
                {
                    string nextTagline = string.IsNullOrWhiteSpace(val) ? NoxConstants.Tagline : val.Trim();
                    await _host.UpdateSettingsAsync(_host.Settings with { BrandTagline = nextTagline });
                    _host.ShowToast("Tagline aktualisiert.");
                    Refresh();
                });
                AddTextInput("Dein Anzeigename (Begrüßung & Startmenü)", _host.Settings.UserProfile.DisplayName, NoxConstants.OwnerDisplayName, async val =>
                {
                    string nextUser = string.IsNullOrWhiteSpace(val) ? NoxConstants.OwnerDisplayName : val.Trim();
                    await _host.UpdateSettingsAsync(_host.Settings with { UserProfile = _host.Settings.UserProfile with { DisplayName = nextUser } });
                    _host.ShowToast($"Anzeigename aktualisiert: {nextUser}");
                    Refresh();
                });
                AddRowButtons("Farb-Presets (Akzent + Sekundär)", NoxDesignTokens.AccentPresets.Select(p => p.Label).ToArray(),
                    NoxDesignTokens.AccentPresets.FirstOrDefault(p => string.Equals(p.AccentHex, _host.Settings.AccentColorHex, StringComparison.OrdinalIgnoreCase)).Label ?? "",
                    async label =>
                    {
                        var preset = NoxDesignTokens.AccentPresets.FirstOrDefault(p => p.Label == label);
                        if (!string.IsNullOrEmpty(preset.AccentHex))
                        {
                            await _host.UpdateSettingsAsync(_host.Settings with
                            {
                                AccentColorHex = preset.AccentHex,
                                SecondaryAccentHex = preset.SecondaryHex,
                                DesignProfile = NoxDesignProfile.Custom
                            });
                            _host.ShowToast($"Farbpreset: {preset.Label}");
                            Refresh();
                        }
                    });
                AddTextInput("Primäre Akzentfarbe (Hex, z. B. #438CFF)", _host.Settings.AccentColorHex, NoxDesignTokens.ElectricBlueHex, async val =>
                {
                    if (!NoxDesignTokens.TryNormalizeHexColor(val, out string hex))
                    {
                        _host.ShowToast("Ungültiger Hex-Farbwert (Format: #RRGGBB oder #AARRGGBB).");
                        return;
                    }
                    await _host.UpdateSettingsAsync(_host.Settings with { AccentColorHex = hex, DesignProfile = NoxDesignProfile.Custom });
                    _host.ShowToast($"Primärfarbe: {hex}");
                    Refresh();
                });
                AddTextInput("Sekundäre Akzentfarbe (Hex, z. B. #8B75FF)", _host.Settings.SecondaryAccentHex, NoxDesignTokens.VioletHex, async val =>
                {
                    if (!NoxDesignTokens.TryNormalizeHexColor(val, out string hex))
                    {
                        _host.ShowToast("Ungültiger Hex-Farbwert (Format: #RRGGBB oder #AARRGGBB).");
                        return;
                    }
                    await _host.UpdateSettingsAsync(_host.Settings with { SecondaryAccentHex = hex, DesignProfile = NoxDesignProfile.Custom });
                    _host.ShowToast($"Sekundärfarbe: {hex}");
                    Refresh();
                });
                AddTextInput("Eigene Hintergrundfarbe (Hex, leer = Standard-Wallpaper)", _host.Settings.CustomBackgroundHex ?? string.Empty, "#090A0E", async val =>
                {
                    if (string.IsNullOrWhiteSpace(val))
                    {
                        await _host.UpdateSettingsAsync(_host.Settings with { CustomBackgroundHex = null, DesignProfile = NoxDesignProfile.Custom });
                        _host.ShowToast("Hintergrundfarbe zurückgesetzt.");
                        Refresh();
                        return;
                    }
                    if (!NoxDesignTokens.TryNormalizeHexColor(val, out string hex))
                    {
                        _host.ShowToast("Ungültiger Hex-Farbwert (Format: #RRGGBB oder #AARRGGBB).");
                        return;
                    }
                    await _host.UpdateSettingsAsync(_host.Settings with { CustomBackgroundHex = hex, DesignProfile = NoxDesignProfile.Custom });
                    _host.ShowToast($"Hintergrundfarbe: {hex}");
                    Refresh();
                });
                AddRowButtons("Schriftgröße (Skalierung)", (string[])["90 %", "100 %", "110 %", "120 %"],
                    $"{Math.Round(_host.Settings.UiFontScale * 100)} %",
                    async label =>
                    {
                        double scale = label switch { "90 %" => 0.9, "110 %" => 1.1, "120 %" => 1.2, _ => 1.0 };
                        await _host.UpdateSettingsAsync(_host.Settings with { UiFontScale = scale });
                        _host.ShowToast($"Schriftgröße: {label}");
                        Refresh();
                    });
                AddRowButtons("Designprofil (6 Komplettpakete)", Enum.GetNames<NoxDesignProfile>(), _host.Settings.DesignProfile.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxDesignProfile prof))
                    {
                        await _host.UpdateSettingsAsync(NoxMaterialSystem.ApplyProfile(_host.Settings, prof));
                        _host.ShowToast($"Designprofil: {prof}");
                    }
                });
                AddRowButtons("Materialvariante (Nox Liquid Material System 2.0)", Enum.GetNames<NoxMaterialVariant>(), _host.Settings.MaterialVariant.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxMaterialVariant mat))
                    {
                        await _host.UpdateSettingsAsync(_host.Settings with { MaterialVariant = mat, DesignProfile = NoxDesignProfile.Custom });
                        _host.ShowToast($"Material: {NoxMaterialSystem.GetMaterial(mat).DisplayName}");
                    }
                });
                AddInfo(NoxMaterialSystem.GetMaterial(_host.Settings.MaterialVariant).TechnicalNote);
                AddRowButtons("Wallpaper", NoxMaterialSystem.Wallpapers.Select(w => w.Id).ToArray(), _host.Settings.WallpaperPreset, async id =>
                {
                    await _host.UpdateSettingsAsync(_host.Settings with { WallpaperPreset = id, CustomWallpaperPath = null, DesignProfile = NoxDesignProfile.Custom });
                    _host.ShowToast($"Wallpaper: {NoxMaterialSystem.GetWallpaper(id).DisplayName}");
                });
                AddActionButton("Eigenes Hintergrundbild wählen (PNG/JPG) …", async () =>
                {
                    var picker = new Windows.Storage.Pickers.FileOpenPicker();
                    IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(_window);
                    WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                    picker.FileTypeFilter.Add(".png");
                    picker.FileTypeFilter.Add(".jpg");
                    picker.FileTypeFilter.Add(".jpeg");
                    picker.FileTypeFilter.Add(".bmp");
                    picker.FileTypeFilter.Add(".webp");
                    var file = await picker.PickSingleFileAsync();
                    if (file is not null && NoxMaterialSystem.IsAllowedCustomWallpaperFile(file.Path))
                    {
                        await _host.UpdateSettingsAsync(_host.Settings with { CustomWallpaperPath = file.Path, DesignProfile = NoxDesignProfile.Custom });
                        _host.ShowToast($"Eigenes Wallpaper geladen: {file.Name}");
                    }
                });
                break;

            case "animations":
                AddToggle("Reduzierte Bewegung (Barrierefreiheit)", _host.Settings.ReducedMotion, async v => await _host.UpdateSettingsAsync(_host.Settings with { ReducedMotion = v }));
                AddInfo("Spring-Animationen im Dock und Ansichtsübergänge werden zusätzlich im Gaming- und Eco-Profil automatisch deaktiviert.");
                break;

            case "desktop":
                AddRowButtons("Desktop-Betriebsmodus", Enum.GetNames<NoxDesktopMode>(), _host.Settings.DesktopMode.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxDesktopMode m))
                    {
                        await _host.UpdateSettingsAsync(_host.Settings with { DesktopMode = m });
                        _window.ApplyDesktopMode(m);
                        _host.ShowToast($"Desktop-Modus: {m}");
                    }
                });
                AddToggle("Desktop-Symbole anzeigen", _host.Settings.ShowDesktopIcons, async v => await _host.UpdateSettingsAsync(_host.Settings with { ShowDesktopIcons = v }));
                AddToggle("Schlanke Desktop-Widgets anzeigen (Uhr & KI-Kapsel)", _host.Settings.ShowDesktopWidgets, async v => await _host.UpdateSettingsAsync(_host.Settings with { ShowDesktopWidgets = v }));
                AddToggle("CPU/RAM-Werte in der oberen Systemleiste anzeigen", _host.Settings.ShowSystemBarTelemetry, async v => await _host.UpdateSettingsAsync(_host.Settings with { ShowSystemBarTelemetry = v }));
                AddToggle("Fensterpositionen beim nächsten Start wiederherstellen", _host.Settings.RestoreWindowSession, async v => await _host.UpdateSettingsAsync(_host.Settings with { RestoreWindowSession = v }));
                AddInfo("Shortcuts: Alt+Leertaste / Strg+K (Suche), F3 / Strg+Tab (Multitasking), Strg+B (Browser), Strg+1..8 (Apps), Strg+Alt+Umschalt+X (Zurück zu Windows).");
                break;

            case "dock":
                AddRowButtons("Dock-Größe", Enum.GetNames<NoxDockSize>(), _host.Settings.DockSize.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxDockSize s))
                        await _host.UpdateSettingsAsync(_host.Settings with { DockSize = s });
                });
                AddRowButtons("Dock-Position", Enum.GetNames<NoxDockPosition>(), _host.Settings.DockPosition.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxDockPosition pos))
                        await _host.UpdateSettingsAsync(_host.Settings with { DockPosition = pos });
                });
                AddToggle("Dock automatisch ausblenden", _host.Settings.DockAutoHide, async v => await _host.UpdateSettingsAsync(_host.Settings with { DockAutoHide = v }));
                AddInfo("Tipp: Symbole im Dock lassen sich per Drag-and-Drop neu sortieren. Rechtsklick öffnet das Kontextmenü.");
                break;

            case "assistant":
                AddInfo("Persönlichkeit, echte lokale Windows-OneCore-Stimmen, Push-to-Talk, Wake-Word-Status, Gedächtnis, Proaktive Assistenz & Vision.");
                AddRowButtons("Persönlichkeitsprofil", Enum.GetNames<Nox.Contracts.Intelligence.NoxPersonalityProfile>(), _host.Settings.PersonalityProfile.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out Nox.Contracts.Intelligence.NoxPersonalityProfile pp))
                    {
                        await _host.UpdateSettingsAsync(_host.Settings with
                        {
                            PersonalityProfile = pp,
                            PersonalityConfig = Nox.Intelligence.NoxPersonalityEngine.GetPreset(pp) with { Language = _host.Settings.Language }
                        });
                        _host.ShowToast($"Persönlichkeit: {Nox.Intelligence.NoxPersonalityEngine.GetDisplayName(pp)}");
                        Refresh();
                    }
                });
                AddInfo("Aktiver Stil: " + Nox.Intelligence.NoxPersonalityEngine.GetPreset(_host.Settings.PersonalityProfile).StyleNote);
                var voices = _host.VoiceSynthesizer.GetVoices();
                if (voices.Count > 0)
                {
                    AddRowButtons("Nox Stimme (lokale OneCore-Stimmen)", voices.Select(v => v.DisplayName).ToArray(),
                        voices.FirstOrDefault(v => v.Id == _host.Settings.VoiceId)?.DisplayName ?? voices[0].DisplayName,
                        async displayName =>
                        {
                            var v = voices.FirstOrDefault(x => x.DisplayName == displayName);
                            if (v is not null)
                            {
                                await _host.UpdateSettingsAsync(_host.Settings with { VoiceId = v.Id, VoiceLanguage = v.Language });
                                _host.ShowToast($"Stimme: {v.DisplayName}");
                                Refresh();
                            }
                        });
                    AddActionButton("Stimme testen (Vorschau lokal abspielen)", () =>
                    {
                        string userName = string.IsNullOrWhiteSpace(_host.Settings.UserProfile?.DisplayName) ? NoxConstants.OwnerDisplayName : _host.Settings.UserProfile.DisplayName;
                        string brandName = string.IsNullOrWhiteSpace(_host.Settings.BrandName) ? NoxConstants.ProductName : _host.Settings.BrandName;
                        _ = _host.SpeakReplyAsync($"Hallo {userName}. Ich bin {brandName} und lokal bereit.");
                    });
                }
                else
                {
                    AddInfo("Keine lokale Sprachsynthese-Stimme auf diesem System erkannt.");
                }
                AddToggle("Antworten automatisch vorlesen", _host.Settings.VoiceAutoSpeakReplies, async v => await _host.UpdateSettingsAsync(_host.Settings with { VoiceAutoSpeakReplies = v }));
                AddRowButtons("Spracherkennung-Sprache", (string[])["de-DE", "en-US"], _host.Settings.VoiceLanguage, async lang =>
                {
                    await _host.UpdateSettingsAsync(_host.Settings with { VoiceLanguage = lang });
                    _host.ShowToast($"Sprach-Eingabe: {lang}");
                });
                AddInfo($"Wake Word („Nox“ / „Hey Nox“): {_host.WakeWordEngine.ProviderName}\n{_host.WakeWordEngine.StatusMessage}\nStandardmäßig AUS — keine dauerhafte Audioaufzeichnung.");
                AddActionButton("Windows Online-Spracherkennung öffnen (Datenschutz)", () =>
                    _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:privacy-speech", out _));
                AddToggle("Automatisches Speichern ins Gedächtnis (Standard: Aus)", _host.Settings.MemoryAutoSave, async v => await _host.UpdateSettingsAsync(_host.Settings with { MemoryAutoSave = v }));
                AddToggle("Neue Gespräche standardmäßig temporär (ohne Gedächtnis)", _host.Settings.TemporaryChatDefault, async v => await _host.UpdateSettingsAsync(_host.Settings with { TemporaryChatDefault = v }));
                AddToggle("Proaktive Hinweise (Akku, CPU, fällige Erinnerungen)", _host.Settings.ProactiveAssistantEnabled, async v => await _host.UpdateSettingsAsync(_host.Settings with { ProactiveAssistantEnabled = v }));
                AddInfo($"Ruhezeiten: {_host.Settings.QuietHoursStartHour:00}:00 – {_host.Settings.QuietHoursEndHour:00}:00 Uhr (respektiert außerdem DND, Gaming- & Focus-Modus).");
                AddToggle("Bild-/Bildschirmkontext erlauben (nur nach Einzel-Bestätigung)", _host.Settings.VisionContextEnabled, async v => await _host.UpdateSettingsAsync(_host.Settings with { VisionContextEnabled = v }));
                AddInfo($"Vision-Status aktives Modell: {(Nox.Intelligence.NoxVisionFoundation.ModelSupportsVision(_host.Settings.ActiveModel) ? "Bildfähig" : "Nicht bildfähig (keine Bilderkennung vorgetäuscht)")}");
                var endpointInfoText = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"], Text = "Lade reale Audio-Geräte …" };
                SettingsContentPanel.Children.Add(endpointInfoText);
                _ = Task.Run(async () =>
                {
                    var eps = await Nox.Platform.Windows.WindowsAudioEndpointCatalog.GetEndpointsAsync();
                    string txt = eps.Count == 0
                        ? "Keine Audio-Geräte gefunden."
                        : "Erkannte Audio-Geräte:\n" + string.Join("\n", eps.Select(e => $"• {(e.IsInput ? "Eingabe" : "Ausgabe")}: {e.Name}{(e.IsDefault ? " (Standard)" : "")}"));
                    DispatcherQueue.TryEnqueue(() => endpointInfoText.Text = txt);
                });
                AddActionButton("Gedächtnis, Aufgaben & Projekte öffnen", () => _host.RequestNavigate(NoxViewKind.Memory));
                AddActionButton("Nox Voice Overlay öffnen", () => _host.RequestVoiceOverlay());
                break;

            case "ai":
                AddRowButtons("Datenschutz-/KI-Modus", Enum.GetNames<NoxPrivacyMode>(), _host.Settings.PrivacyMode.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxPrivacyMode m))
                    {
                        await _host.UpdateSettingsAsync(_host.Settings with { PrivacyMode = m });
                        _host.ShowToast($"KI-Modus: {m}");
                    }
                });
                AddRowButtons("Nox Modellprofil", Enum.GetNames<NoxModelProfile>(), _host.Settings.AiModelProfile.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxModelProfile mp))
                    {
                        await _host.UpdateSettingsAsync(_host.Settings with { AiModelProfile = mp });
                        _host.ShowToast($"Modellprofil: {mp}");
                    }
                });
                AddToggle("Intelligentes Routing (lokale Daten bleiben lokal)", _host.Settings.AiAutoRoutingEnabled, async v => await _host.UpdateSettingsAsync(_host.Settings with { AiAutoRoutingEnabled = v }));
                AddToggle("Lokales Gedächtnis in KI-Antworten nutzen", _host.Settings.MemoryEnabled, async v => await _host.UpdateSettingsAsync(_host.Settings with { MemoryEnabled = v }));
                AddToggle("Vor App-Start via KI bestätigen", _host.Settings.ConfirmBeforeLaunchViaAi, async v => await _host.UpdateSettingsAsync(_host.Settings with { ConfirmBeforeLaunchViaAi = v }));
                double totalRamGb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024d * 1024d * 1024d);
                if (totalRamGb <= 0) totalRamGb = 8.0;
                AddInfo($"Nutzungslimit (Cloud): {_host.Settings.AiDailyTokenLimit:N0} Tokens/Tag (geschätzt; lokale Modelle unbegrenzt).\n" +
                    Nox.Intelligence.NoxModelEngine.RecommendLocalModelForHardware(totalRamGb));
                AddActionButton("Nox KI & API Hub öffnen", () => _host.RequestNavigate(NoxViewKind.Intelligence));
                break;

            case "providers":
                AddInfo("Konfigurierte KI-Anbieter (API-Schlüssel liegen ausschließlich im Windows Credential Manager):");
                foreach (var p in _host.Settings.Providers)
                {
                    AddInfo($"• {p.DisplayName} ({p.Kind}) — {p.BaseUrl} · {(p.Enabled ? "Aktiv" : "Aus")}");
                }
                AddActionButton("Provider im API Hub konfigurieren", () => _host.RequestNavigate(NoxViewKind.Intelligence));
                break;

            case "language":
                AddRowButtons("UI-Sprache", (string[])["de-DE", "en-US"], _host.Settings.Language, async lang =>
                {
                    await _host.UpdateSettingsAsync(_host.Settings with { Language = lang });
                    _host.ShowToast($"Sprache: {lang}");
                });
                break;

            case "privacy":
                AddRowButtons("Netzwerkmodus", Enum.GetNames<NoxNetworkMode>(), _host.Settings.NetworkMode.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxNetworkMode n))
                    {
                        await _host.UpdateSettingsAsync(_host.Settings with { NetworkMode = n });
                        _host.ShowToast($"Netzwerkmodus: {n}");
                    }
                });
                AddToggle("Sensible Gedächtniseinträge mit DPAPI verschlüsseln", _host.Settings.EncryptSensitiveMemory, async v => await _host.UpdateSettingsAsync(_host.Settings with { EncryptSensitiveMemory = v }));
                AddInfo("Autorisierte Ordner für KI-Dateisuche:\n" + string.Join("\n", _host.Settings.AuthorizedFolders.Select(f => "• " + f)));
                break;

            case "security":
                AddInfo("• Least Privilege: Nox.exe läuft als asInvoker.\n• Redirect-Schutz: AiProviderHub setzt AllowAutoRedirect = false.\n• Browser-Isolation: Keine Host-Bridge, gefährliche Schemata blockiert, Webinhalte = IsUntrustedOrigin.\n• Deterministischer Permission Broker (Level 0–5, Level 5 dauerhaft gesperrt) + Audit-Log in SQLite.");
                AddActionButton("Audit-Log im Gedächtnis öffnen", () => _host.RequestNavigate(NoxViewKind.Memory));
                break;

            case "gaming":
                AddInfo($"Registrierte Spielprofile: {_host.Settings.GameProfiles.Count} (inkl. Roblox). Aktiver Status: {(_host.GamingMonitor.IsGamingModeActive ? "Gaming-Modus aktiv" : "Standard")}.");
                AddActionButton("Nox Gaming Engine öffnen", () => _host.RequestNavigate(NoxViewKind.Gaming));
                break;

            case "performance":
                AddRowButtons("Leistungsprofil", Enum.GetNames<NoxPerformanceProfile>(), _host.Settings.PerformanceProfile.ToString(), async name =>
                {
                    if (Enum.TryParse(name, out NoxPerformanceProfile p))
                    {
                        PerformanceProfileSpec spec = AdaptivePerformanceProfiles.GetSpec(p);
                        await _host.UpdateSettingsAsync(_host.Settings with
                        {
                            PerformanceProfile = p,
                            VisualMode = p == NoxPerformanceProfile.Custom ? _host.Settings.VisualMode : spec.RecommendedVisualMode,
                            ReducedMotion = !spec.EnableAnimations
                        });
                        _host.ShowToast($"Profil: {p}");
                    }
                });
                AddToggle("Effekte bei schwacher Hardware automatisch anpassen", _host.Settings.AutoAdaptHardware, async v => await _host.UpdateSettingsAsync(_host.Settings with { AutoAdaptHardware = v }));
                break;

            case "devices":
                DisplayInfo d = _host.DisplayInfo.GetDisplayInfo();
                AddInfo($"Aktuelles Gerät: {d.MonitorCount} Monitor(e), {d.PrimaryWidthPx}×{d.PrimaryHeightPx} @ {d.ScaleFactorPercent:0}% ({d.SystemDpi} DPI).\nNox Connect verbindet zwei Windows-PCs im lokalen Netz. Den Empfang schaltest du für jedes Gerät einzeln ein.");
                AddActionButton("Nox Connect öffnen", () => _host.RequestNavigate(NoxViewKind.Devices));
                break;

            case "developer":
                AddToggle("Entwicklermodus (zusätzliche Diagnosehinweise)", _host.Settings.DeveloperMode, async v => await _host.UpdateSettingsAsync(_host.Settings with { DeveloperMode = v }));
                AddInfo($"Pfade:\n• Einstellungen: {_host.Paths.SettingsFilePath}\n• Datenbank: {_host.Paths.DatabaseFilePath}\n• Logs: {_host.Paths.LogsDirectory}");
                AddActionButton("Datenordner öffnen", () => _host.ProcessLauncher.TryRevealPath(_host.Paths.RootDirectory, out _));
                AddActionButton("Protokolle öffnen", () => _host.ProcessLauncher.TryRevealPath(_host.Paths.LogsDirectory, out _));
                break;

            case "updates":
                var winStat = Nox.Platform.Windows.WindowsSystemStatusService.GetSnapshot();
                AddInfo($"Windows-System (schreibgeschützte Delegation — Nox verändert keine Windows-Updates!):\n• Edition: {winStat.WindowsEdition}\n• Version: {winStat.DisplayVersion} (Build {winStat.BuildText})\n• Neustart ausstehend: {(winStat.RebootPending ? "Ja" : "Nein")}\n• Defender: {winStat.DefenderStatus}\n• Firewall: {winStat.FirewallStatus}");
                AddActionButton("Offizielles Windows Update öffnen", () => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:windowsupdate", out _));
                AddActionButton("Windows-Sicherheit öffnen", () => _host.ProcessLauncher.TryOpenWindowsSettings("windowsdefender:", out _));
                AddInfo("Nox-eigene Updates (Phase V9.0): Signierte Auto-Updates werden erst mit echtem Code-Signing-Zertifikat aktiviert.");
                break;

            case "recovery":
                AddInfo($"5 unabhängige Rückkehrwege zu Windows:\n1. Button „Zurück zu Windows“ oben rechts\n2. Notfall-Tastenkombination: {NoxConstants.EmergencyExitHotkeyDisplay}\n3. System-Tray-Menü neben der Windows-Uhr\n4. Normales Beenden (Alt+F4 / Task-Manager)\n5. Eigenständiges Werkzeug: Nox.Recovery.exe (ohne WinUI 3)");
                AddActionButton("Nox.Recovery.exe starten", () => _window.LaunchRecoveryTool());
                AddActionButton("Einstellungen auf Standard zurücksetzen", async () =>
                {
                    await _host.SettingsStore.ResetToDefaultsAsync();
                    var defaults = await _host.SettingsStore.LoadAsync();
                    await _host.UpdateSettingsAsync(defaults);
                    _host.ShowToast("Einstellungen wurden zurückgesetzt.");
                    Refresh();
                });
                AddActionButton("Nox vollständig beenden", () => _window.SafeExitNox());
                break;

            case "about":
                string aboutBrand = string.IsNullOrWhiteSpace(_host.Settings.BrandName) ? NoxConstants.ProductName : _host.Settings.BrandName;
                string aboutOwner = string.IsNullOrWhiteSpace(_host.Settings.UserProfile?.DisplayName) ? NoxConstants.OwnerDisplayName : _host.Settings.UserProfile.DisplayName;
                string aboutTagline = string.IsNullOrWhiteSpace(_host.Settings.BrandTagline) ? NoxConstants.Tagline : _host.Settings.BrandTagline;
                AddInfo($"{aboutBrand} {NoxConstants.DisplayVersion} · Vertragsversion {NoxConstants.ContractVersion}\nAnzeigename: {aboutOwner}\n{aboutTagline}");
                foreach (ModuleStatusInfo mod in FeatureRegistry.GetCatalog())
                {
                    Brush b = mod.Status switch
                    {
                        FeatureStatus.Tested => (Brush)Application.Current.Resources["NoxSuccessBrush"],
                        FeatureStatus.Implemented => (Brush)Application.Current.Resources["NoxIceBlueBrush"],
                        FeatureStatus.Prepared => (Brush)Application.Current.Resources["NoxWarningBrush"],
                        _ => (Brush)Application.Current.Resources["NoxTextMutedBrush"]
                    };
                    var row = new Grid { ColumnSpacing = 12 };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var nTb = new TextBlock { Text = $"{mod.ModuleName} ({mod.Phase})", FontSize = 12, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] };
                    var sTb = new TextBlock { Text = mod.Status.ToString(), FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = b };
                    var dTb = new TextBlock { Text = mod.Notes, FontSize = 12, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"], TextWrapping = TextWrapping.Wrap };
                    Grid.SetColumn(nTb, 0); Grid.SetColumn(sTb, 1); Grid.SetColumn(dTb, 2);
                    row.Children.Add(nTb); row.Children.Add(sTb); row.Children.Add(dTb);
                    SettingsContentPanel.Children.Add(row);
                }
                break;
        }
    }

    private void AddInfo(string text) => SettingsContentPanel.Children.Add(new TextBlock
    {
        Text = text,
        FontSize = 13,
        LineHeight = 20,
        TextWrapping = TextWrapping.Wrap,
        Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"]
    });

    private void AddToggle(string header, bool initial, Action<bool> onChanged)
    {
        var ts = new ToggleSwitch { Header = header, IsOn = initial, OnContent = "Aktiv", OffContent = "Aus" };
        ts.Toggled += (_, _) => onChanged(ts.IsOn);
        SettingsContentPanel.Children.Add(ts);
    }

    private void AddActionButton(string label, Action onClick)
    {
        var btn = new Button
        {
            Content = label,
            Style = (Style)Application.Current.Resources["NoxPillButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Left
        };
        btn.Click += (_, _) => onClick();
        SettingsContentPanel.Children.Add(btn);
    }

    private void AddTextInput(string header, string initial, string placeholder, Action<string> onApply)
    {
        SettingsContentPanel.Children.Add(new TextBlock
        {
            Text = header,
            Style = (Style)Application.Current.Resources["NoxLabelStyle"]
        });
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var tb = new TextBox
        {
            Text = initial,
            PlaceholderText = placeholder,
            Style = (Style)Application.Current.Resources["NoxSearchBoxStyle"],
            MaxWidth = 420,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var btn = new Button
        {
            Content = "Übernehmen",
            Style = (Style)Application.Current.Resources["NoxPrimaryButtonStyle"],
            Padding = new Thickness(12, 6, 12, 6)
        };
        btn.Click += (_, _) => onApply(tb.Text ?? string.Empty);
        Grid.SetColumn(tb, 0);
        Grid.SetColumn(btn, 1);
        grid.Children.Add(tb);
        grid.Children.Add(btn);
        SettingsContentPanel.Children.Add(grid);
    }

    private void AddRowButtons(string header, IReadOnlyList<string> options, string active, Action<string> onSelect)
    {
        SettingsContentPanel.Children.Add(new TextBlock
        {
            Text = header,
            Style = (Style)Application.Current.Resources["NoxLabelStyle"]
        });
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (string opt in options)
        {
            bool isAct = string.Equals(opt, active, StringComparison.OrdinalIgnoreCase);
            var btn = new Button
            {
                Content = opt,
                Padding = new Thickness(12, 6, 12, 6),
                FontSize = 12,
                Style = (Style)Application.Current.Resources[isAct ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"]
            };
            btn.Click += (_, _) => onSelect(opt);
            sp.Children.Add(btn);
        }
        SettingsContentPanel.Children.Add(sp);
    }
}
