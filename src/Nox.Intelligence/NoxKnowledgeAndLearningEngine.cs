using Nox.Contracts.Agents;
using Nox.Security;

namespace Nox.Intelligence;

/// <summary>
/// V6.2 Agent Learning Foundation — speichert ausschließlich kontrollierbare Erfahrungen,
/// Präferenzen &amp; Workflow-Tipps (KEIN Modelltraining und KEINE automatische Änderung von Sicherheitsregeln!).
/// </summary>
public static class NoxLearningGuard
{
    public static string ExplicitClarification =>
        "Hinweis: Lokale Erfahrungen verbessern nur Arbeitsabläufe und Vorschläge — sie trainieren NICHT die Gewichte des KI-Modells.";

    public static bool CanRecordKnowledge(NoxKnowledgeEntry entry, out string reason)
    {
        if (!entry.IsTrustedUserProvided)
        {
            reason = "Nicht vertrauenswürdige externe Inhalte werden nicht automatisch in das Projektwissen übernommen (Memory-Poisoning-Schutz).";
            return false;
        }
        PromptRiskAssessment risk = PromptInjectionGuard.Assess(entry.Content);
        if (risk.HasSuspiciousPatterns)
        {
            reason = $"Wissenseintrag blockiert (verdächtige Steuerungsmuster: {string.Join(", ", risk.MatchedSignals)}).";
            return false;
        }
        reason = string.Empty;
        return true;
    }

    public static bool IsSafeLearningCategory(string category) =>
        category is "Experience" or "Preference" or "WorkflowTip" or "SkillSuggestion";
}
