using Nox.Security;

namespace Nox.Intelligence;

public enum ResearchConfidence
{
    VerifiedFact,
    SourceClaim,
    ModelInterpretation,
    Uncertain,
    Unavailable
}

public sealed record ResearchEntry(string Statement, ResearchConfidence Confidence, string? SourceLabel = null);

public sealed record ResearchReport(string Query, bool LiveSearchAvailable, IReadOnlyList<ResearchEntry> Entries, string SummaryNote);

/// <summary>
/// V6.0 Nox Research Engine — kontrollierte Quellen- & Fakten-Klassifikation.
/// Erfindet niemals Quellen oder Suchergebnisse; fehlende Such-APIs werden ehrlich gemeldet.
/// </summary>
public static class NoxResearchEngine
{
    public static ResearchReport BuildHonestOfflineReport(string query, IReadOnlyList<NoxContextSource>? authorizedDocs = null)
    {
        List<ResearchEntry> entries = [];
        if (authorizedDocs is { Count: > 0 })
        {
            foreach (NoxContextSource doc in authorizedDocs)
            {
                string safe = PromptInjectionGuard.WrapUntrustedContent(doc.Label, doc.Content.Length > 400 ? doc.Content[..400] + "…" : doc.Content);
                entries.Add(new ResearchEntry(safe, ResearchConfidence.SourceClaim, doc.Label));
            }
        }

        entries.Add(new ResearchEntry(
            "Live-Websuche ist ohne angebundene Such-API nicht verfügbar. Es werden keine Suchergebnisse oder Quellen erfunden.",
            ResearchConfidence.Unavailable));

        return new ResearchReport(
            query,
            LiveSearchAvailable: false,
            entries,
            authorizedDocs is { Count: > 0 }
                ? $"{authorizedDocs.Count} autorisierte Quelle(n) geprüft · keine Live-Websuche."
                : "Keine Live-Websuche konfiguriert — autorisierte Dokumente oder Browser-Seiten übergeben.");
    }
}
