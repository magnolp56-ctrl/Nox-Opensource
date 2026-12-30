namespace Nox.Contracts;

/// <summary>
/// Betriebsmodi der Nox-Desktop-Umgebung.
/// </summary>
public enum NoxShellMode
{
    App = 0,
    Desktop = 1,
    Performance = 2
}

/// <summary>
/// Visuelle Darstellungsmodi — alle nutzen dieselbe funktionale Oberfläche.
/// </summary>
public enum NoxVisualMode
{
    Minimal = 0,
    Premium = 1,
    Glass = 2,
    Performance = 3,
    Custom = 4
}

/// <summary>
/// Datenschutz- und KI-Betriebsmodus (Standard: LocalFirst).
/// </summary>
public enum NoxPrivacyMode
{
    LocalFirst = 0,
    Cloud = 1,
    Hybrid = 2,
    OfflineNoApi = 3
}

/// <summary>
/// Netzwerkmodus (Standard: LocalNetwork).
/// </summary>
public enum NoxNetworkMode
{
    Offline = 0,
    LocalNetwork = 1,
    AllowApprovedCloud = 2
}

/// <summary>
/// Verbindliches Berechtigungsmodell gemäß Sicherheitsarchitektur (Level 0–4).
/// </summary>
public enum PermissionLevel
{
    Level0ReadInfo = 0,
    Level1SafeLocal = 1,
    Level2AuthorizedFileOrApp = 2,
    Level3ConfirmableSystemChange = 3,
    Level4CriticalAdmin = 4,
    Level5Restricted = 5
}

public enum NoxModelProfile
{
    NoxFast = 0,
    NoxBalanced = 1,
    NoxAdvanced = 2,
    NoxMax = 3,
    NoxLocal = 4,
    NoxResearch = 5
}

public enum NoxBrowserWorkspace
{
    Personal = 0,
    Development = 1,
    Research = 2,
    Gaming = 3,
    School = 4,
    Business = 5,
    Custom = 6
}

/// <summary>
/// Implementierungsstatus für Feature- und Modultransparenz.
/// </summary>
public enum FeatureStatus
{
    Implemented,
    Tested,
    Experimental,
    Prepared,
    NotImplemented,
    Blocked
}

/// <summary>
/// Adaptive Leistungsprofile für unterschiedliche Hardware- und Nutzungsszenarien.
/// </summary>
public enum NoxPerformanceProfile
{
    Eco = 0,
    Balanced = 1,
    Premium = 2,
    Gaming = 3,
    Custom = 4
}

/// <summary>
/// Klar getrennte Desktop-Betriebsmodi (V4.0).
/// </summary>
public enum NoxDesktopMode
{
    Standard = 0,
    ImmersiveDesktop = 1,
    Performance = 2
}

/// <summary>
/// Materialvarianten des Nox Liquid Material System 2.0.
/// </summary>
public enum NoxMaterialVariant
{
    ClearGlass = 0,
    DarkGlass = 1,
    SilverGlass = 2,
    FrostedGlass = 3,
    Solid = 4,
    Performance = 5
}

/// <summary>
/// Vollständig vorkonfigurierte Designprofile.
/// </summary>
public enum NoxDesignProfile
{
    Signature = 0,
    LiquidGlass = 1,
    DarkSilver = 2,
    Minimal = 3,
    Performance = 4,
    Custom = 5
}

public enum NoxDockPosition
{
    Bottom = 0,
    Left = 1,
    Right = 2
}

public enum NoxDockSize
{
    Compact = 0,
    Normal = 1,
    Large = 2
}

public enum NoxWorkspaceKind
{
    Desktop = 0,
    Work = 1,
    Gaming = 2
}

public enum NoxSnapZone
{
    None = 0,
    LeftHalf = 1,
    RightHalf = 2,
    CenterFocus = 3,
    Maximized = 4
}

public enum NoxShortcutProfile
{
    WindowsNative = 0,
    NoxDefault = 1,
    NoxProductivity = 2,
    NoxGaming = 3,
    NoxCustom = 4
}

public enum NoxFileConflictPolicy
{
    RenameCopy = 0,
    Skip = 1,
    Overwrite = 2
}

/// <summary>
/// Navigationsziele innerhalb der Nox-Desktop-Oberfläche.
/// </summary>
public enum NoxViewKind
{
    Home,
    Launcher,
    Browser,
    Intelligence,
    Gaming,
    ControlCenter,
    Memory,
    Settings,
    Explorer,
    Terminal,
    SystemMonitor,
    AppManager,
    Notes,
    Calculator,
    Gallery,
    Diagnostics,
    Agents,
    Evolution,
    Devices
}
