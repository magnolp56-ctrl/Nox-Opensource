using Nox.Contracts;
using Nox.Contracts.Sdk;

namespace Nox.Core;

public sealed record VisualModeProfile(
    NoxVisualMode Mode,
    string DisplayNameDe,
    string DescriptionDe,
    bool EnableGlassBackdrop,
    bool EnableAnimations,
    bool EnableSpecularBorders,
    double SurfaceOpacity,
    double CornerRadiusMedium);

/// <summary>
/// V5.2 Nox Signature Design Language — zentrale Tokens für Farben, Typografie,
/// Abstände, Rundungen, Motion-Dauern und visuelle Modusprofile (plattformunabhängig).
/// </summary>
public static class NoxDesignTokens
{
    // Kanonische V5.2 Signature Farbwerte
    public const string ObsidianHex = "#08090C";
    public const string GraphiteHex = "#14171D";
    public const string CarbonHex = "#20242C";
    public const string TitaniumHex = "#8993A3";
    public const string SilverHex = "#C4CBD6";
    public const string IceHex = "#EAF4FF";
    public const string ElectricBlueHex = "#438CFF";
    public const string CyanHex = "#6DDCFF";
    public const string VioletHex = "#8B75FF";

    // Zentrale Layout- & Motion-Tokens
    public const double RadiusCard = 18;
    public const double RadiusDock = 24;
    public const double RadiusControl = 12;
    public const double RadiusPill = 999;
    public const double SpaceXs = 4;
    public const double SpaceSm = 8;
    public const double SpaceMd = 14;
    public const double SpaceLg = 20;
    public const int MotionFastMs = 120;
    public const int MotionNormalMs = 180;
    public const int MotionWindowMs = 220;

    public static NoxDesignTokenPalette DarkPalette { get; } = new(
        DeepBlack: ObsidianHex,
        Graphite: GraphiteHex,
        DarkSilver: CarbonHex,
        Silver: SilverHex,
        IceBlue: ElectricBlueHex,
        VioletAccent: VioletHex,
        SurfaceElevated: CarbonHex,
        TextPrimary: IceHex,
        TextSecondary: SilverHex,
        TextMuted: TitaniumHex,
        Success: "#4FD1A5",
        Warning: "#F0B866",
        Error: "#F27474");

    public static IReadOnlyList<VisualModeProfile> VisualModes { get; } =
    [
        new(NoxVisualMode.Minimal, "Minimal", "Klare, ruhige Flächen ohne unnötige Effekte.", false, true, false, 0.98, 12),
        new(NoxVisualMode.Premium, "Premium", "Ausgewogene Tiefe, dezente Kantenbeleuchtung und sanfte Übergänge.", true, true, true, 0.92, 16),
        new(NoxVisualMode.Glass, "Glass", "Liquid-Glass-inspiriertes Transluzenz-System mit adaptivem Fallback.", true, true, true, 0.84, 18),
        new(NoxVisualMode.Performance, "Performance", "Maximale Reaktionsgeschwindigkeit, minimale GPU- und RAM-Last.", false, false, false, 1.0, 10),
        new(NoxVisualMode.Custom, "Custom", "Benutzerdefinierte Akzente und Kontrastwerte auf derselben Oberfläche.", true, true, true, 0.88, 16)
    ];

    public static IReadOnlyList<(string Id, string Label, string AccentHex, string SecondaryHex)> AccentPresets { get; } =
    [
        ("electric-blue", "Electric Blue", "#438CFF", "#8B75FF"),
        ("cyan", "Cyan", "#6DDCFF", "#438CFF"),
        ("emerald", "Emerald", "#4FD1A5", "#38BDF8"),
        ("amber", "Amber", "#F0B866", "#EA580C"),
        ("rose", "Rose", "#F472B6", "#8B75FF"),
        ("violet", "Violet", "#8B75FF", "#438CFF"),
        ("titanium", "Titanium", "#C4CBD6", "#64748B")
    ];

    public static bool TryNormalizeHexColor(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input)) return false;
        string clean = input.Trim().TrimStart('#');
        if (clean.Length is not (6 or 8) || !clean.All(char.IsAsciiHexDigit))
        {
            return false;
        }

        normalized = "#" + clean.ToUpperInvariant();
        return true;
    }

    public static VisualModeProfile GetProfile(NoxVisualMode mode, bool reducedMotion)
    {
        VisualModeProfile baseProfile = VisualModes.FirstOrDefault(p => p.Mode == mode) ?? VisualModes[2];
        return reducedMotion ? baseProfile with { EnableAnimations = false } : baseProfile;
    }
}
