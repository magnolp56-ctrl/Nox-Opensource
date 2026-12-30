using Nox.Contracts.Intelligence;

namespace Nox.Contracts.Sdk;

/// <summary>
/// Vorbereitete App-Manifest-Definition für das Nox SDK (Phase 8) sowie spätere Android-/Wear-OS-Clients.
/// </summary>
public sealed record NoxAppManifest(
    string AppId,
    string Name,
    string Version,
    string SdkContractVersion,
    IReadOnlyList<PermissionLevel> RequestedPermissions,
    bool SupportsStandalone,
    string EntryPoint);

public sealed record NoxDesignTokenPalette(
    string DeepBlack,
    string Graphite,
    string DarkSilver,
    string Silver,
    string IceBlue,
    string VioletAccent,
    string SurfaceElevated,
    string TextPrimary,
    string TextSecondary,
    string TextMuted,
    string Success,
    string Warning,
    string Error);

public sealed record BrowserBookmark(
    string Id,
    string Title,
    string Url,
    DateTimeOffset CreatedAtUtc);

public sealed record BrowserDownloadRecord(
    string Id,
    string FileName,
    string TargetPath,
    long BytesReceived,
    long? TotalBytes,
    string State,
    DateTimeOffset StartedAtUtc);

public sealed record GameProfile(
    string Id,
    string DisplayName,
    string ProcessName,
    string LauncherSource,
    bool AutoEnableGamingMode = false,
    bool Enabled = true,
    bool ReduceAnimations = true);

public sealed record NoxWindowBoundsRecord(
    string AppId,
    double X,
    double Y,
    double Width,
    double Height,
    bool IsMaximized = false,
    bool IsMinimized = false,
    NoxWorkspaceKind Workspace = NoxWorkspaceKind.Desktop);

public sealed record NoxShortcutBinding(
    string CommandId,
    string DisplayName,
    string Gesture,
    string Category,
    bool Enabled = true,
    bool IsReservedOsProtected = false,
    string? Notes = null);

public sealed record NoxFileAssociation(
    string Pattern,
    string TargetAppId,
    string DisplayLabel,
    bool Enabled = true);

public sealed record NoxSettingsModel
{
    public int SchemaVersion { get; init; } = 5;
    public string BrandName { get; init; } = NoxConstants.ProductName;
    public string BrandTagline { get; init; } = NoxConstants.Tagline;
    public string Language { get; init; } = NoxConstants.DefaultLanguage;
    public NoxShellMode ShellMode { get; init; } = NoxShellMode.Desktop;
    public NoxDesktopMode DesktopMode { get; init; } = NoxDesktopMode.ImmersiveDesktop;
    public NoxVisualMode VisualMode { get; init; } = NoxVisualMode.Glass;
    public NoxDesignProfile DesignProfile { get; init; } = NoxDesignProfile.Signature;
    public NoxMaterialVariant MaterialVariant { get; init; } = NoxMaterialVariant.DarkGlass;
    public NoxPerformanceProfile PerformanceProfile { get; init; } = NoxPerformanceProfile.Balanced;
    public bool AutoAdaptHardware { get; init; } = true;
    public string WallpaperPreset { get; init; } = "nox-horizon";
    public string? CustomWallpaperPath { get; init; }
    public bool AnimatedWallpaper { get; init; } = true;
    public string AccentColorHex { get; init; } = "#438CFF";
    public string SecondaryAccentHex { get; init; } = "#8B75FF";
    public double GlassIntensity { get; init; } = 0.78;
    public double UiFontScale { get; init; } = 1.0;
    public bool SoundEffectsEnabled { get; init; }
    public bool DockCompactMode { get; init; }
    public NoxDockPosition DockPosition { get; init; } = NoxDockPosition.Bottom;
    public NoxDockSize DockSize { get; init; } = NoxDockSize.Normal;
    public bool DockAutoHide { get; init; }
    public bool ShowDesktopIcons { get; init; } = true;
    public bool ShowDesktopWidgets { get; init; } = true;
    public bool ShowSystemBarTelemetry { get; init; }
    public bool ShowSystemBarClockCenter { get; init; } = true;
    public bool RestoreWindowSession { get; init; } = true;
    public bool DoNotDisturb { get; init; }
    public bool CaptureWindowsKeyInImmersive { get; init; } = true;
    public bool NightModeEnabled { get; init; }
    public bool FocusModeEnabled { get; init; }
    public bool BatterySaverModeEnabled { get; init; }
    public bool AutoModeNightSchedule { get; init; }
    public int NightModeStartHour { get; init; } = 21;
    public int NightModeEndHour { get; init; } = 6;
    public bool AutoModeBatterySaver { get; init; } = true;
    public int BatterySaverThresholdPercent { get; init; } = 25;
    public List<string> StartMenuPinnedAppIds { get; init; } = [];
    public string SearchHotkeyDisplay { get; init; } = NoxConstants.UniversalSearchHotkeyDisplay;
    public NoxShortcutProfile ShortcutProfile { get; init; } = NoxShortcutProfile.NoxDefault;
    public List<NoxShortcutBinding> CustomShortcuts { get; init; } = [];
    public List<NoxFileAssociation> FileAssociations { get; init; } = [];
    public List<string> ExplorerFavorites { get; init; } = [];
    public double TerminalFontSize { get; init; } = 13.0;
    public string TerminalProfileId { get; init; } = "powershell";
    public List<string> DockPinnedAppIds { get; init; } = [];
    public List<NoxWindowBoundsRecord> SavedWindows { get; init; } = [];
    public NoxPrivacyMode PrivacyMode { get; init; } = NoxPrivacyMode.LocalFirst;
    public NoxNetworkMode NetworkMode { get; init; } = NoxNetworkMode.LocalNetwork;
    public bool ReducedMotion { get; init; }
    public bool AutostartEnabled { get; init; } // Standardmäßig deaktiviert während Testphase!
    public bool MemoryEnabled { get; init; } = true;
    public bool MemoryAutoSave { get; init; }
    public bool TemporaryChatDefault { get; init; }
    public string? ActiveProjectId { get; init; }
    public bool VoiceEnabled { get; init; }
    public bool VoiceAutoSpeakReplies { get; init; }
    public bool WakeWordEnabled { get; init; } // Standardmäßig AUS bis explizit aktiviert!
    public double WakeWordSensitivity { get; init; } = 0.65;
    public string? VoiceId { get; init; }
    public string VoiceLanguage { get; init; } = "de-DE";
    public double VoiceRate { get; init; } = 1.0;
    public double VoicePitch { get; init; } = 1.0;
    public double VoiceVolume { get; init; } = 0.85;
    public string? PreferredMicrophoneId { get; init; }
    public string? PreferredSpeakerId { get; init; }
    public string PushToTalkHotkeyDisplay { get; init; } = NoxConstants.PushToTalkHotkeyDisplay;
    public NoxPersonalityProfile PersonalityProfile { get; init; } = NoxPersonalityProfile.Standard;
    public NoxPersonalityConfig PersonalityConfig { get; init; } = new();
    public NoxUserProfile UserProfile { get; init; } = new();
    public bool ProactiveAssistantEnabled { get; init; } = true;
    public int QuietHoursStartHour { get; init; } = 22;
    public int QuietHoursEndHour { get; init; } = 7;
    public bool VisionContextEnabled { get; init; }
    public bool NotificationsEnabled { get; init; } = true;
    public bool DeveloperMode { get; init; }
    public bool EncryptSensitiveMemory { get; init; } = true;
    public bool ConfirmBeforeLaunchViaAi { get; init; } = true;
    public string ActiveProviderId { get; init; } = "ollama-local";
    public string ActiveModel { get; init; } = "";
    public string EmergencyHotkey { get; init; } = NoxConstants.EmergencyExitHotkeyDisplay;
    public string AssistantPersonality { get; init; } = "Sachlich, präzise, professionell und lokal-orientiert.";
    public string BrowserHomeUrl { get; init; } = "https://www.startpage.com";
    public string BrowserSearchEngine { get; init; } = "https://www.startpage.com/sp/search?query={query}";
    public bool BrowserBlockPopups { get; init; } = true;
    public bool BrowserPrivateModeDefault { get; init; }
    public bool BrowserEnableJavaScript { get; init; } = true;
    public bool BrowserVerticalTabs { get; init; }
    public bool BrowserTrackingProtection { get; init; } = true;
    public bool BrowserAutoSleepTabs { get; init; } = true;
    public NoxBrowserWorkspace BrowserActiveWorkspace { get; init; } = NoxBrowserWorkspace.Personal;
    public NoxModelProfile AiModelProfile { get; init; } = NoxModelProfile.NoxBalanced;
    public bool AiAutoRoutingEnabled { get; init; } = true;
    public int AiDailyTokenLimit { get; init; } = 100_000;
    public double AiDailyCostLimitUsd { get; init; }
    public List<BrowserBookmark> BrowserBookmarks { get; init; } = [];
    public List<GameProfile> GameProfiles { get; init; } = [];
    public List<string> AuthorizedFolders { get; init; } = [];
    public List<AiProviderConfig> Providers { get; init; } = [];
    public string? CustomBackgroundHex { get; init; }
}
