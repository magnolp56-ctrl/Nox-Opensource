using System.Text.Json;
using Nox.Contracts;
using Nox.Contracts.Sdk;

namespace Nox.Core;

public sealed record NoxShortcutConflict(string Gesture, IReadOnlyList<string> CommandIds, string Message);

/// <summary>
/// Zentrale Shortcut Registry für Nox V5.1 (5 Profile, Konflikterkennung,
/// strenger Schutz reservierter Windows-Systemkombinationen, keinerlei Keylogging).
/// </summary>
public static class NoxShortcutRegistry
{
    public static IReadOnlySet<string> ReservedOsGestures { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Strg+Alt+Entf",
        "Ctrl+Alt+Delete",
        "Win+L",
        "Strg+Umschalt+Esc",
        "Ctrl+Shift+Esc"
    };

    public static IReadOnlySet<string> WindowsShellProtectedNotes { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Win", "Win+E", "Win+I", "Win+S", "Win+A", "Win+N", "Win+D", "Win+Tab", "Win+R"
    };

    public static List<NoxShortcutBinding> GetProfileBindings(NoxShortcutProfile profile)
    {
        string prefix = profile switch
        {
            NoxShortcutProfile.WindowsNative => "Strg+Umschalt+",
            NoxShortcutProfile.NoxGaming => "Strg+Alt+Umschalt+",
            _ => "Strg+Alt+"
        };

        bool isGaming = profile == NoxShortcutProfile.NoxGaming;

        return
        [
            new("search", "Nox Suche öffnen", isGaming ? "Strg+K" : "Alt+Leertaste", "System", true, false, "Konfliktsichere Spotlight-Suche."),
            new("summon", "Nox in den Vordergrund", "Strg+Alt+Leertaste", "System", true, false, "Stellt Nox jederzeit wieder her."),
            new("run", "Nox Ausführen (Run)", $"{prefix}R", "System", !isGaming, false, "Ersatz für Win+R (von Windows reserviert)."),
            new("explorer", "Nox Explorer öffnen", $"{prefix}E", "Apps", !isGaming, false, "Ersatz für Win+E (von Windows reserviert)."),
            new("settings", "Nox Settings öffnen", $"{prefix}I", "Apps", !isGaming, false, "Ersatz für Win+I (von Windows reserviert)."),
            new("terminal", "Nox Terminal öffnen", $"{prefix}T", "Apps", !isGaming, false, "Nativer Multi-Tab-Shell-Host."),
            new("monitor", "Nox System Monitor", $"{prefix}M", "Apps", !isGaming, false, "Alternativ zu Strg+Umschalt+Esc (geschützt)."),
            new("control", "Kontrollzentrum öffnen", $"{prefix}A", "System", !isGaming, false, "Ersatz für Win+A."),
            new("desktop", "Alle Fenster minimieren", $"{prefix}D", "Fenster", !isGaming, false, "Zeigt den Nox Desktop."),
            new("multitasking", "Multitasking-Übersicht", "F3", "Fenster", !isGaming, false, "Arbeitsbereiche & offene Fenster."),
            new("browser", "Nox Browser öffnen", "Strg+B", "Apps", !isGaming, false, "Innerhalb von Nox."),
            new("notes", "Nox Notes öffnen", $"{prefix}N", "Apps", !isGaming, false, "Markdown- & Texteditor."),
            new("calculator", "Nox Rechner öffnen", $"{prefix}C", "Apps", !isGaming, false, "Standard, Wissenschaftlich, Einheiten."),
            new("emergency_exit", "Zurück zu Windows (Notfall)", NoxConstants.EmergencyExitHotkeyDisplay, "Sicherheit", true, true, "Immer aktiv — nicht deaktivierbar."),
            new("win_lock", "Windows Sperren (System)", "Win+L", "Sicherheit", true, true, "Unverändert von Windows geschützt."),
            new("win_cad", "Windows Sicherheitsoptionen", "Strg+Alt+Entf", "Sicherheit", true, true, "Unverändert von Windows geschützt."),
            new("win_taskmgr", "Windows Task-Manager", "Strg+Umschalt+Esc", "Sicherheit", true, true, "Bleibt jederzeit erreichbar.")
        ];
    }

    public static IReadOnlyList<NoxShortcutConflict> DetectConflicts(IEnumerable<NoxShortcutBinding> bindings)
    {
        List<NoxShortcutConflict> conflicts = [];
        List<NoxShortcutBinding> active = bindings.Where(b => b.Enabled && !string.IsNullOrWhiteSpace(b.Gesture)).ToList();

        foreach (IGrouping<string, NoxShortcutBinding> g in active.GroupBy(b => b.Gesture.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            if (g.Count() > 1)
            {
                conflicts.Add(new NoxShortcutConflict(
                    g.Key,
                    g.Select(x => x.CommandId).ToList(),
                    $"Doppelbelegung erkannt: ‚{g.Key}‘ wird von {g.Count()} Aktionen verwendet."));
            }
        }

        foreach (NoxShortcutBinding b in active)
        {
            if (!b.IsReservedOsProtected && ReservedOsGestures.Contains(b.Gesture.Trim()))
            {
                conflicts.Add(new NoxShortcutConflict(
                    b.Gesture,
                    [b.CommandId],
                    $"‚{b.Gesture}‘ ist von Windows sicherheitsreserviert und kann nicht umgeleitet werden."));
            }
        }

        return conflicts;
    }

    public static string NormalizeGestureKey(string gesture) =>
        string.Join("+", gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.Trim()));

    private static readonly JsonSerializerOptions ProfileJsonOptions = new() { WriteIndented = true };

    public static string ExportBindingsJson(IReadOnlyList<NoxShortcutBinding> bindings) =>
        JsonSerializer.Serialize(bindings, ProfileJsonOptions);

    public static IReadOnlyList<NoxShortcutBinding> ImportBindingsJson(string json)
    {
        List<NoxShortcutBinding>? parsed = JsonSerializer.Deserialize<List<NoxShortcutBinding>>(json, ProfileJsonOptions);
        if (parsed is null || parsed.Count == 0)
        {
            throw new InvalidDataException("Leeres oder ungültiges Shortcut-Profil.");
        }

        // Notfall-Kürzel dürfen durch Import niemals entfernt werden.
        if (!parsed.Any(b => b.CommandId == "emergency_exit"))
        {
            parsed.Add(new NoxShortcutBinding("emergency_exit", "Zurück zu Windows (Notfall)", NoxConstants.EmergencyExitHotkeyDisplay, "Sicherheit", true, true, "Automatisch wiederhergestellt."));
        }
        return parsed;
    }
}
