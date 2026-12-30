using Nox.Contracts;

namespace Nox.Core;

public sealed record PerformanceProfileSpec(
    NoxPerformanceProfile Profile,
    string DisplayNameDe,
    string DescriptionDe,
    NoxVisualMode RecommendedVisualMode,
    int TelemetryIntervalMs,
    bool EnableAnimations,
    bool EnableAmbientEffects,
    bool EnableGpuSampling);

/// <summary>
/// Adaptive Leistungsprofile und realistische Hardware-Empfehlung (keine Fake-Boosts).
/// </summary>
public static class AdaptivePerformanceProfiles
{
    public static IReadOnlyList<PerformanceProfileSpec> All { get; } =
    [
        new(NoxPerformanceProfile.Eco, "Eco", "Minimale Akku- und CPU-Last, 5-s-Telemetrie, keine Effekte.", NoxVisualMode.Minimal, 5000, false, false, false),
        new(NoxPerformanceProfile.Balanced, "Balanced", "Ausgewogene Effekte & niedrige Last (empfohlen für 8 GB / Dual-Core).", NoxVisualMode.Premium, 2500, true, true, true),
        new(NoxPerformanceProfile.Premium, "Premium", "Volles Liquid-Glass-Erlebnis mit weichen Animationen.", NoxVisualMode.Glass, 2000, true, true, true),
        new(NoxPerformanceProfile.Gaming, "Gaming", "Reduzierte Nox-Effekte & pausierte Ambient-Ebene während Spielen.", NoxVisualMode.Performance, 4000, false, false, true),
        new(NoxPerformanceProfile.Custom, "Custom", "Nutzt deine manuell gewählten Darstellungs- und Bewegungseinstellungen.", NoxVisualMode.Custom, 2500, true, true, true)
    ];

    public static PerformanceProfileSpec GetSpec(NoxPerformanceProfile profile) =>
        All.FirstOrDefault(p => p.Profile == profile) ?? All[1];

    public static NoxPerformanceProfile RecommendForHardware(long totalRamBytes, int logicalProcessors, bool onBattery)
    {
        if (onBattery)
        {
            return NoxPerformanceProfile.Eco;
        }

        double ramGb = totalRamBytes / (1024d * 1024d * 1024d);
        if (ramGb <= 8.5 || logicalProcessors <= 4)
        {
            return NoxPerformanceProfile.Balanced;
        }

        return NoxPerformanceProfile.Premium;
    }
}

public sealed record WallpaperPresetInfo(
    string Id,
    string DisplayName,
    string Description,
    string TopColorHex,
    string MiddleColorHex,
    string BottomColorHex,
    string PrimaryOrbHex,
    string SecondaryOrbHex);

/// <summary>
/// Eigenständige, prozedural gerenderte Nox-Hintergrundthemen (keine externen/geschützten Bilder).
/// </summary>
public static class WallpaperPresets
{
    public static IReadOnlyList<WallpaperPresetInfo> All { get; } =
    [
        new("nox-midnight", "Nox Midnight", "Tiefschwarz mit kühlem Eisblau- und dezentem Violettschimmer.", "#D9090A0E", "#CF10131C", "#D9151225", "#6676B8FF", "#59956BFF"),
        new("aurora-veil", "Aurora Veil", "Dunkles Graphit mit ruhigem Nordlicht-Verlauf.", "#D9080B12", "#CF0D1824", "#D9141226", "#664FD1A5", "#5C76B8FF"),
        new("obsidian-violet", "Obsidian Violet", "Konzentriertes Anthrazit mit violetter Kantenstimmung.", "#E009080E", "#D414111E", "#E01B142B", "#66956BFF", "#4476B8FF"),
        new("solid-graphite", "Solid Graphite", "Minimalistisch, ruhig und maximal energiesparend.", "#FF0C0D12", "#FF0E1016", "#FF0C0D12", "#00000000", "#00000000")
    ];

    public static WallpaperPresetInfo Get(string? id) =>
        All.FirstOrDefault(w => string.Equals(w.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
