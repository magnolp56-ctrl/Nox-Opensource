using Nox.Contracts.Memory;

namespace Nox.Intelligence;

/// <summary>
/// V6.1 Lokale Aufgaben- &amp; Erinnerungslogik (Zeitzonen-/DST-sicher, Wiederkehr, verpasste Erinnerungen).
/// </summary>
public static class NoxTaskEngine
{
    public const string RuntimeScopeNote =
        "Erinnerungen werden zugestellt, solange Nox geöffnet ist. Beim nächsten Start werden verpasste Erinnerungen automatisch gemeldet (kein dauerhafter Hintergrunddienst installiert).";

    public static DateTimeOffset? ComputeNextOccurrence(DateTimeOffset dueUtc, NoxTaskRecurrence recurrence, TimeZoneInfo? localZone = null)
    {
        if (recurrence == NoxTaskRecurrence.None) return null;
        TimeZoneInfo tz = localZone ?? TimeZoneInfo.Local;
        DateTime local = TimeZoneInfo.ConvertTime(dueUtc, tz).DateTime;
        DateTime nextLocal = recurrence switch
        {
            NoxTaskRecurrence.Daily => local.AddDays(1),
            NoxTaskRecurrence.Weekly => local.AddDays(7),
            NoxTaskRecurrence.Monthly => local.AddMonths(1),
            _ => local
        };

        // Sommerzeit-/Winterzeit-Übergang sicher behandeln
        if (tz.IsInvalidTime(nextLocal)) nextLocal = nextLocal.AddHours(1);
        TimeSpan offset = tz.GetUtcOffset(nextLocal);
        return new DateTimeOffset(nextLocal, offset).ToUniversalTime();
    }

    public static IReadOnlyList<NoxTaskItem> GetDueReminders(IReadOnlyList<NoxTaskItem> tasks, DateTimeOffset nowUtc) =>
        tasks
            .Where(t => !t.IsCompleted)
            .Where(t => (t.SnoozedUntilUtc ?? t.DueAtUtc) is { } due && due <= nowUtc)
            .OrderBy(t => t.SnoozedUntilUtc ?? t.DueAtUtc)
            .ToList();

    public static NoxTaskItem CompleteTask(NoxTaskItem task, DateTimeOffset nowUtc)
    {
        if (task.Recurrence != NoxTaskRecurrence.None && task.DueAtUtc.HasValue)
        {
            DateTimeOffset? next = ComputeNextOccurrence(task.DueAtUtc.Value, task.Recurrence);
            return task with { DueAtUtc = next, SnoozedUntilUtc = null, IsCompleted = false, UpdatedAtUtc = nowUtc };
        }
        return task with { IsCompleted = true, SnoozedUntilUtc = null, UpdatedAtUtc = nowUtc };
    }

    public static NoxTaskItem Snooze(NoxTaskItem task, TimeSpan delay, DateTimeOffset nowUtc) =>
        task with { SnoozedUntilUtc = nowUtc.Add(delay), UpdatedAtUtc = nowUtc };
}
