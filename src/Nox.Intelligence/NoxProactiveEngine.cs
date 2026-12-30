using Nox.Contracts.Intelligence;
using Nox.Contracts.Memory;

namespace Nox.Intelligence;

/// <summary>
/// V6.1 Kontrollierte, regelbasierte proaktive Assistenz mit Ruhezeiten, DND, Gaming-/Focus-Schutz
/// und Cooldown gegen Hinweis-Spam.
/// </summary>
public sealed class NoxProactiveEngine
{
    private readonly Dictionary<string, DateTimeOffset> _lastShownByKey = new(StringComparer.OrdinalIgnoreCase);
    public TimeSpan DefaultCooldown { get; set; } = TimeSpan.FromMinutes(30);

    public static bool IsWithinQuietHours(int hourLocal, int startHour, int endHour)
    {
        if (startHour == endHour) return false;
        return startHour < endHour
            ? hourLocal >= startHour && hourLocal < endHour
            : hourLocal >= startHour || hourLocal < endHour;
    }

    public IReadOnlyList<NoxProactiveHint> Evaluate(
        bool enabled,
        bool doNotDisturb,
        bool gamingMode,
        bool focusMode,
        int localHour,
        int quietStartHour,
        int quietEndHour,
        int? batteryPercent,
        bool isCharging,
        double cpuPercent,
        IReadOnlyList<NoxTaskItem> dueReminders,
        DateTimeOffset nowUtc)
    {
        if (!enabled || doNotDisturb || gamingMode || focusMode || IsWithinQuietHours(localHour, quietStartHour, quietEndHour))
            return [];

        List<NoxProactiveHint> hints = [];

        if (batteryPercent is <= 20 && !isCharging && CanEmit("battery-low", nowUtc))
        {
            hints.Add(new NoxProactiveHint(
                "battery-low", "Energie", "Niedriger Akkustand",
                $"Akkustand liegt bei {batteryPercent} %. Energiesparmodus aktivieren?",
                Priority: 2, nowUtc, SuggestedAction: "mode:battery"));
        }

        if (cpuPercent >= 90 && CanEmit("cpu-high", nowUtc))
        {
            hints.Add(new NoxProactiveHint(
                "cpu-high", "Leistung", "Hohe CPU-Auslastung",
                $"Aktuelle CPU-Auslastung: {cpuPercent:0} %. System Monitor öffnen?",
                Priority: 1, nowUtc, SuggestedAction: "app:systemmonitor"));
        }

        foreach (NoxTaskItem task in dueReminders.Take(2))
        {
            string key = $"reminder:{task.Id}";
            if (CanEmit(key, nowUtc))
            {
                hints.Add(new NoxProactiveHint(
                    key, "Erinnerung", task.Title,
                    string.IsNullOrWhiteSpace(task.Notes) ? "Diese Erinnerung ist fällig." : task.Notes!,
                    Priority: 2, nowUtc, SuggestedAction: "app:memory"));
            }
        }

        return hints;
    }

    private bool CanEmit(string key, DateTimeOffset nowUtc)
    {
        if (_lastShownByKey.TryGetValue(key, out DateTimeOffset last) && nowUtc - last < DefaultCooldown)
            return false;
        _lastShownByKey[key] = nowUtc;
        return true;
    }
}
