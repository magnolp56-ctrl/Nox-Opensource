using Nox.Contracts;
using Nox.Contracts.Sdk;

namespace Nox.Core;

public sealed record NoxMaterialSpec(
    NoxMaterialVariant Variant,
    string DisplayName,
    string Description,
    bool UsesNativeBackdrop,
    bool PreferAcrylic,
    float TintOpacity,
    float LuminosityOpacity,
    string TintHex,
    string SurfaceBrushHex,
    string WindowChromeHex,
    string DockFillHex,
    string RimTopHex,
    string RimBottomHex,
    double CardCornerRadius,
    string TechnicalNote);

public sealed record NoxDesignProfileSpec(
    NoxDesignProfile Profile,
    string DisplayName,
    string Description,
    NoxMaterialVariant Material,
    NoxVisualMode VisualMode,
    string WallpaperPreset,
    string AccentHex,
    string SecondaryAccentHex,
    double GlassIntensity,
    bool EnableAnimations,
    bool AnimatedWallpaper);

public sealed record NoxAppDescriptor(
    string AppId,
    string DisplayName,
    string ShortLabel,
    string Glyph,
    string GradientStartHex,
    string GradientEndHex,
    double DefaultWidth,
    double DefaultHeight,
    bool ShowOnDesktop,
    bool IsExternal,
    NoxViewKind? ViewKind = null,
    string? ExternalTarget = null);

public sealed record NoxWallpaperEntry(
    string Id,
    string DisplayName,
    string Description,
    string AssetRelativePath,
    string RecommendedAccentHex,
    string RecommendedSecondaryHex,
    bool IsLightVariant = false);

/// <summary>
/// Nox Liquid Material System 2.0 — zentrale Steuerung aller Materialien, Designprofile,
/// App-Icon-Identitäten und Hintergrundbilder.
/// </summary>
public static class NoxMaterialSystem
{
    public static IReadOnlyList<NoxMaterialSpec> Materials { get; } =
    [
        new(NoxMaterialVariant.ClearGlass, "Nox Clear Glass", "Maximale Transparenz mit feiner Lichtbrechung und klarer Kantenbeleuchtung.",
            true, true, 0.42f, 0.62f, "#0B0D14", "#A812151E", "#DA12151F", "#B810131C", "#66FFFFFF", "#5576B8FF", 20,
            "Echter Windows DesktopAcrylic-Backdrop (mit visuellem Glass-Layer-Stack)."),
        new(NoxMaterialVariant.DarkGlass, "Nox Dark Glass", "Tiefschwarzes Rauchglas mit hoher Lesbarkeit und ruhiger räumlicher Tiefe.",
            true, true, 0.72f, 0.84f, "#090A0E", "#D611131B", "#F010121A", "#D911141E", "#52FFFFFF", "#5A956BFF", 18,
            "Echter Windows DesktopAcrylic-Backdrop mit dunklem Tint-Overlay."),
        new(NoxMaterialVariant.SilverGlass, "Nox Silver Glass", "Kühles Graphit-Silber mit dezenter metallischer Randreflexion.",
            true, false, 0.68f, 0.80f, "#181C24", "#D01B1F29", "#EC181C26", "#D2171B24", "#70DFE6F0", "#4A76B8FF", 18,
            "Echter Windows Mica-Alt-Backdrop mit kühler Silber-Tönung."),
        new(NoxMaterialVariant.FrostedGlass, "Nox Frosted Glass", "Stark satinierte Oberfläche für optimale Textlesbarkeit über hellen Wallpapers.",
            true, true, 0.84f, 0.94f, "#101219", "#E6141720", "#F4141722", "#E212151E", "#4AFFFFFF", "#44956BFF", 16,
            "Echter Windows DesktopAcrylic-Backdrop mit hoher Luminosity-Opacity."),
        new(NoxMaterialVariant.Solid, "Nox Solid", "Klar definierte opake Flächen ohne Transparenz (maximaler Kontrast).",
            false, false, 1.0f, 1.0f, "#0B0C11", "#F213151C", "#FF14161D", "#F511131A", "#33BFC5CE", "#33343840", 14,
            "Solid-Fallback ohne Hintergrundunschärfe (ideal für maximale Lesbarkeit)."),
        new(NoxMaterialVariant.Performance, "Nox Performance Material", "Minimale GPU-/Speicherlast ohne Backdrop-Filter oder Ambient-Layer.",
            false, false, 1.0f, 1.0f, "#090A0E", "#FF12141A", "#FF14161C", "#FF0E1015", "#2E343840", "#2E343840", 12,
            "Reines Solid-Rendering ohne GPU-Composition-Blur.")
    ];

    public static IReadOnlyList<NoxDesignProfileSpec> DesignProfiles { get; } =
    [
        new(NoxDesignProfile.Signature, "Nox Obsidian", "Ausgewogene V5.2 Signature-Identität: Obsidian, Electric Blue & dezentes Violet.",
            NoxMaterialVariant.DarkGlass, NoxVisualMode.Glass, "nox-horizon", "#438CFF", "#8B75FF", 0.84, true, true),
        new(NoxDesignProfile.LiquidGlass, "Nox Graphite Glass", "Transluzentes Graphite Glass über räumlicher Liquid-Silk-Atmosphäre.",
            NoxMaterialVariant.ClearGlass, NoxVisualMode.Glass, "nox-liquid", "#6DDCFF", "#8B75FF", 0.68, true, true),
        new(NoxDesignProfile.DarkSilver, "Nox Titanium", "Architektonisches Titanium-Silber mit ruhigen Mica-Oberflächen.",
            NoxMaterialVariant.SilverGlass, NoxVisualMode.Premium, "nox-silver", "#C4CBD6", "#438CFF", 0.78, true, false),
        new(NoxDesignProfile.Minimal, "Nox Minimal", "Klare, reduzierte Ruhe mit maximalem Kontrast und wenig Bewegung.",
            NoxMaterialVariant.Solid, NoxVisualMode.Minimal, "nox-graphite", "#C4CBD6", "#438CFF", 0.96, false, false),
        new(NoxDesignProfile.Performance, "Nox Performance", "Optimiert für 8-GB-Laptops und Gaming: null Blur, null Hintergrundmotion.",
            NoxMaterialVariant.Performance, NoxVisualMode.Performance, "nox-graphite", "#438CFF", "#8B75FF", 1.0, false, false),
        new(NoxDesignProfile.Custom, "Nox Custom", "Behält alle deine individuellen Farb-, Glas- und Wallpaper-Wahlmöglichkeiten.",
            NoxMaterialVariant.DarkGlass, NoxVisualMode.Custom, "nox-horizon", "#438CFF", "#8B75FF", 0.82, true, true)
    ];

    public static IReadOnlyList<NoxWallpaperEntry> Wallpapers { get; } =
    [
        new("nox-horizon", "Nox Horizon", "Tiefschwarzer Horizont mit fließendem Eisblau- und Violett-Lichtband.",
            "Assets/wallpapers/nox-horizon.png", "#76B8FF", "#956BFF"),
        new("nox-liquid", "Liquid Silk", "Räumliche Glas-Bögen in Kobaltblau, Silber und sanftem Ultraviolett.",
            "Assets/wallpapers/nox-liquid.png", "#8BC6FF", "#A782FF"),
        new("nox-aurora", "Aurora Glass", "Ruhige Nordlicht-Wellen in Petrol, Eisblau und Tiefschwarz.",
            "Assets/wallpapers/nox-aurora.png", "#4FD1A5", "#76B8FF"),
        new("nox-silver", "Dark Silver", "Minimalistische metallische Silber-Kurven über Anthrazit.",
            "Assets/wallpapers/nox-silver.png", "#C8D2E0", "#76B8FF"),
        new("nox-daylight", "Arctic Frost", "Helle, elegante Nebelsilber-Variante für helle Umgebungen.",
            "Assets/wallpapers/nox-daylight.png", "#3B7BD9", "#7C56E0", IsLightVariant: true),
        new("nox-graphite", "Solid Graphite", "Zeitloser, energiesparender Dunkelverlauf ohne Ablenkung.",
            "Assets/wallpapers/nox-graphite.png", "#BFC5CE", "#76B8FF")
    ];

    public static IReadOnlyList<NoxAppDescriptor> DefaultApps { get; } =
    [
        new("home", "Nox Home Hub", "Home Hub", "\uE80F", "#3B82F6", "#6D28D9", 1060, 660, true, false, NoxViewKind.Home),
        new("explorer", "Nox Explorer", "Explorer", "\uE8B7", "#38BDF8", "#0284C7", 1160, 690, true, false, NoxViewKind.Explorer),
        new("launcher", "App-Launcher", "Apps", "\uE71D", "#0EA5E9", "#2563EB", 900, 610, true, false, NoxViewKind.Launcher),
        new("browser", "Nox Browser", "Browser", "\uE774", "#2563EB", "#7C3AED", 1160, 700, true, false, NoxViewKind.Browser),
        new("terminal", "Nox Terminal", "Terminal", "\uE756", "#1E293B", "#0F172A", 1040, 640, true, false, NoxViewKind.Terminal),
        new("intelligence", "Nox KI", "Nox KI", "\uE99A", "#60A5FA", "#A855F7", 1180, 690, true, false, NoxViewKind.Intelligence),
        new("monitor", "System Monitor", "Monitor", "\uE9D9", "#06B6D4", "#3B82F6", 1140, 690, true, false, NoxViewKind.SystemMonitor),
        new("gaming", "Nox Gaming", "Gaming", "\uE7FC", "#10B981", "#6366F1", 1040, 660, false, false, NoxViewKind.Gaming),
        new("notes", "Nox Notes", "Notes", "\uE70B", "#F59E0B", "#EA580C", 1020, 650, true, false, NoxViewKind.Notes),
        new("calculator", "Nox Rechner", "Rechner", "\uE8EF", "#64748B", "#475569", 470, 640, false, false, NoxViewKind.Calculator),
        new("gallery", "Nox Galerie", "Galerie", "\uE91B", "#EC4899", "#8B5CF6", 1080, 680, false, false, NoxViewKind.Gallery),
        new("appmanager", "App-Manager", "Programme", "\uE74C", "#14B8A6", "#0284C7", 1060, 660, false, false, NoxViewKind.AppManager),
        new("diagnostics", "Nox Diagnose", "Diagnose", "\uE9D5", "#F97316", "#EF4444", 1040, 650, false, false, NoxViewKind.Diagnostics),
        new("agents", "Nox Agents", "Agents", "\uE950", "#438CFF", "#8B75FF", 1220, 720, false, false, NoxViewKind.Agents),
        new("evolution", "MCP Studio & Evolution", "Evolution", "\uE943", "#6DDCFF", "#438CFF", 1240, 730, false, false, NoxViewKind.Evolution),
        new("devices", "Nox Connect · Geräte", "Connect", "\uE772", "#6DDCFF", "#8B75FF", 1060, 730, false, false, NoxViewKind.Devices),
        new("memory", "Gedächtnis & Audit", "Memory", "\uE82D", "#8B5CF6", "#EC4899", 980, 620, false, false, NoxViewKind.Memory),
        new("settings", "Nox Settings", "Settings", "\uE713", "#64748B", "#334155", 1100, 680, true, false, NoxViewKind.Settings)
    ];

    public static NoxMaterialSpec GetMaterial(NoxMaterialVariant variant) =>
        Materials.FirstOrDefault(m => m.Variant == variant) ?? Materials[1];

    public static NoxDesignProfileSpec GetProfile(NoxDesignProfile profile) =>
        DesignProfiles.FirstOrDefault(p => p.Profile == profile) ?? DesignProfiles[0];

    public static NoxWallpaperEntry GetWallpaper(string? id) =>
        Wallpapers.FirstOrDefault(w => string.Equals(w.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Wallpapers[0];

    public static NoxSettingsModel ApplyProfile(NoxSettingsModel current, NoxDesignProfile profile)
    {
        NoxDesignProfileSpec spec = GetProfile(profile);
        if (profile == NoxDesignProfile.Custom)
        {
            return current with { DesignProfile = profile };
        }

        return current with
        {
            DesignProfile = profile,
            MaterialVariant = spec.Material,
            VisualMode = spec.VisualMode,
            WallpaperPreset = spec.WallpaperPreset,
            CustomWallpaperPath = null,
            AccentColorHex = spec.AccentHex,
            SecondaryAccentHex = spec.SecondaryAccentHex,
            GlassIntensity = spec.GlassIntensity,
            ReducedMotion = !spec.EnableAnimations,
            AnimatedWallpaper = spec.AnimatedWallpaper,
            DesktopMode = profile == NoxDesignProfile.Performance ? NoxDesktopMode.Performance : current.DesktopMode,
            PerformanceProfile = profile == NoxDesignProfile.Performance ? NoxPerformanceProfile.Eco : current.PerformanceProfile
        };
    }

    public static bool IsAllowedCustomWallpaperFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp";
    }
}
