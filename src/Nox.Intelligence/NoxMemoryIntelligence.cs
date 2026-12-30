using System.Text.RegularExpressions;
using Nox.Contracts.Memory;
using Nox.Security;

namespace Nox.Intelligence;

/// <summary>
/// V6.1 Memory Intelligence — Privacy-First-Filter gegen Secret-/Memory-Poisoning,
/// Relevanz-/Projekt-Retrieval, Konflikthinweise und ehrliche Lösch-Erklärung.
/// </summary>
public static class NoxMemoryIntelligence
{
    private static readonly Regex[] BlockedSecretPatterns =
    [
        new(@"(?i)(passwort|password|kennwort)\s*[:=]", RegexOptions.Compiled),
        new(@"(?i)(api[-_\s]?key|bearer\s+[A-Za-z0-9._\-]{12,}|session[-_\s]?token|kreditkarte|iban\s*[:=])", RegexOptions.Compiled),
        new(@"\bsk-[A-Za-z0-9_\-]{16,}\b", RegexOptions.Compiled)
    ];

    public static bool CanStoreAsMemory(
        string title,
        string content,
        bool isUntrustedSource,
        out string rejectionReason)
    {
        rejectionReason = string.Empty;
        if (isUntrustedSource)
        {
            rejectionReason = "Externe/unvertrauenswürdige Inhalte dürfen keine dauerhaften Erinnerungen anlegen (Memory-Poisoning-Schutz).";
            return false;
        }

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content))
        {
            rejectionReason = "Titel und Inhalt dürfen nicht leer sein.";
            return false;
        }

        string combined = $"{title}\n{content}";
        foreach (Regex rx in BlockedSecretPatterns)
        {
            if (rx.IsMatch(combined))
            {
                rejectionReason = "Blockiert: Passwörter, API-Schlüssel, Sitzungstokens oder Zahlungsdaten werden standardmäßig nicht im Gedächtnis gespeichert.";
                return false;
            }
        }

        PromptRiskAssessment risk = PromptInjectionGuard.Assess(combined);
        if (risk.HasSuspiciousPatterns)
        {
            rejectionReason = $"Blockiert: Verdächtige Steuerungsmuster erkannt ({string.Join(", ", risk.MatchedSignals)}).";
            return false;
        }

        return true;
    }

    public static IReadOnlyList<MemoryItem> RetrieveRelevant(
        IReadOnlyList<MemoryItem> allMemories,
        string query,
        string? activeProjectId = null,
        int maxResults = 6,
        DateTimeOffset? nowUtc = null)
    {
        DateTimeOffset now = nowUtc ?? DateTimeOffset.UtcNow;
        string[] terms = (query ?? string.Empty)
            .Split([' ', ',', '.', '?', '!', ';', ':', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length >= 3)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return allMemories
            .Where(m => m.ExpiresAtUtc is null || m.ExpiresAtUtc > now)
            // Strikte Projekttrennung: fremde Projekte werden nicht eingemischt!
            .Where(m => string.IsNullOrWhiteSpace(m.ProjectId) ||
                        (!string.IsNullOrWhiteSpace(activeProjectId) &&
                         string.Equals(m.ProjectId, activeProjectId, StringComparison.OrdinalIgnoreCase)))
            .Select(m => (Item: m, Score: Score(m, terms, activeProjectId, now)))
            .Where(x => terms.Length == 0 || x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Item.UpdatedAtUtc)
            .Take(Math.Clamp(maxResults, 1, 20))
            .Select(x => x.Item)
            .ToList();
    }

    private static double Score(MemoryItem item, string[] terms, string? activeProjectId, DateTimeOffset now)
    {
        double score = item.Confidence switch
        {
            MemoryConfidence.Confirmed => 1.5,
            MemoryConfidence.Inferred => 0.7,
            _ => 0.3
        };

        if (!string.IsNullOrWhiteSpace(activeProjectId) &&
            string.Equals(item.ProjectId, activeProjectId, StringComparison.OrdinalIgnoreCase))
        {
            score += 2.0;
        }

        string haystack = $"{item.Title} {item.Content}";
        foreach (string term in terms)
        {
            if (item.Title.Contains(term, StringComparison.OrdinalIgnoreCase)) score += 3.0;
            else if (haystack.Contains(term, StringComparison.OrdinalIgnoreCase)) score += 1.5;
        }

        double ageDays = Math.Max(0, (now - item.UpdatedAtUtc).TotalDays);
        score += Math.Max(0, 1.0 - ageDays / 90.0);
        return score;
    }

    public static string BuildMemoryPromptBlock(IReadOnlyList<MemoryItem> relevant)
    {
        if (relevant.Count == 0) return string.Empty;
        IEnumerable<string> lines = relevant.Select(m =>
        {
            string tag = m.Confidence == MemoryConfidence.Confirmed ? "bestätigt" :
                         m.Confidence == MemoryConfidence.Inferred ? "abgeleitet" : "unbestätigt";
            string proj = string.IsNullOrWhiteSpace(m.ProjectId) ? "" : $", Projekt:{m.ProjectId}";
            return $"- [{m.Category}/{tag}{proj}] {m.Title}: {SecretRedactor.Redact(m.Content)}";
        });
        return "\nAutorisiertes lokales Wissen (trenne bestätigte Fakten von abgeleiteten Annahmen):\n" + string.Join("\n", lines);
    }

    public static string BuildDeletionNotice() =>
        "Hinweis zur Löschung: Die Einträge wurden aus der lokalen SQLite-Gedächtnistabelle entfernt. " +
        "Bereits gespeicherte Gesprächsverläufe, manuell erstellte Backups/Exporte sowie Daten bei externen Cloud-KI-Anbietern bleiben davon unberührt.";
}
