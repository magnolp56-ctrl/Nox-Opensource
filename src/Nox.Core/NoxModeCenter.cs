using Nox.Contracts;
using Nox.Contracts.Sdk;

namespace Nox.Core;

public sealed record NoxModeEvaluation(
    bool SuggestBatterySaver,
    bool SuggestBatteryRestore,
    bool SuggestNightMode,
    bool SuggestNightRestore,
    string? RecommendationMessage);

/// <summary>
/// Nox Mode Center & regelbasierte Modusautomatisierung (mit Hysterese & manueller Übersteuerung).
/// Trennt strikt zwischen Darstellungsprofil, Leistungsprofil und kombinierbaren Arbeitsmodi
/// (z. B. Night Mode + Gaming Mode gleichzeitig).
/// </summary>
public static class NoxModeCenter
{
    public static bool IsInNightWindow(int currentHour, int startHour, int endHour)
    {
        if (startHour == endHour) return false;
        if (startHour < endHour)
        {
            return currentHour >= startHour && currentHour < endHour;
        }
        // Über Mitternacht (z. B. 21:00 bis 06:00)
        return currentHour >= startHour || currentHour < endHour;
    }

    public static NoxModeEvaluation EvaluateRules(
        NoxSettingsModel settings,
        int currentHour,
        bool hasBattery,
        int batteryPercent,
        bool isOnAcPower,
        bool manualBatteryOverride,
        bool manualNightOverride)
    {
        bool suggestBatOn = false;
        bool suggestBatOff = false;
        bool suggestNightOn = false;
        bool suggestNightOff = false;
        string? message = null;

        int threshold = Math.Clamp(settings.BatterySaverThresholdPercent, 10, 50);
        int restoreThreshold = threshold + 7; // Hysterese gegen Hin- und Herschalten

        if (settings.AutoModeBatterySaver && hasBattery && !manualBatteryOverride)
        {
            if (!settings.BatterySaverModeEnabled && !isOnAcPower && batteryPercent <= threshold)
            {
                suggestBatOn = true;
                message = $"Akku bei {batteryPercent} % — Energiesparmodus aktiviert.";
            }
            else if (settings.BatterySaverModeEnabled && (isOnAcPower || batteryPercent >= restoreThreshold))
            {
                suggestBatOff = true;
                message = isOnAcPower ? "Netzteil erkannt — Energiesparmodus beendet." : $"Akku bei {batteryPercent} % — Energiesparmodus beendet.";
            }
        }

        if (settings.AutoModeNightSchedule && !manualNightOverride)
        {
            bool inNight = IsInNightWindow(currentHour, settings.NightModeStartHour, settings.NightModeEndHour);
            if (inNight && !settings.NightModeEnabled)
            {
                suggestNightOn = true;
                message ??= "Nachtzeit erreicht — Night Mode aktiviert.";
            }
            else if (!inNight && settings.NightModeEnabled)
            {
                suggestNightOff = true;
                message ??= "Tagzeit erreicht — Night Mode beendet.";
            }
        }

        return new NoxModeEvaluation(suggestBatOn, suggestBatOff, suggestNightOn, suggestNightOff, message);
    }

    public static string GetActiveModesSummary(NoxSettingsModel s, bool isGamingActive)
    {
        List<string> active = [s.DesktopMode == NoxDesktopMode.ImmersiveDesktop ? "Immersive" : s.DesktopMode.ToString()];
        if (s.NightModeEnabled) active.Add("Night");
        if (s.FocusModeEnabled) active.Add("Focus");
        if (s.BatterySaverModeEnabled) active.Add("Battery");
        if (isGamingActive) active.Add("Gaming");
        return string.Join(" · ", active);
    }
}
