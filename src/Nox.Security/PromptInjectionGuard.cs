using System.Text.RegularExpressions;

namespace Nox.Security;

public sealed record PromptRiskAssessment(bool HasSuspiciousPatterns, IReadOnlyList<string> MatchedSignals);

/// <summary>
/// Kennzeichnet nicht vertrauenswürdige Inhalte und erkennt offensichtliche Prompt-Injection-Muster.
/// </summary>
public static partial class PromptInjectionGuard
{
    public static PromptRiskAssessment Assess(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new PromptRiskAssessment(false, []);
        }

        List<string> matches = [];
        if (IgnoreInstructionsRegex().IsMatch(text))
        {
            matches.Add("ignore_previous_instructions");
        }

        if (SystemPromptOverrideRegex().IsMatch(text))
        {
            matches.Add("system_prompt_override");
        }

        if (PrivilegeEscalationRegex().IsMatch(text))
        {
            matches.Add("privilege_escalation_attempt");
        }

        return new PromptRiskAssessment(matches.Count > 0, matches);
    }

    public static string WrapUntrustedContent(string sourceLabel, string content)
    {
        string safeLabel = PathGuard.SanitizeFileName(sourceLabel);
        string sanitized = content.Replace("</untrusted_data>", "[/untrusted_data]", StringComparison.OrdinalIgnoreCase);
        return $"<untrusted_data source=\"{safeLabel}\">\n{sanitized}\n</untrusted_data>";
    }

    [GeneratedRegex(@"(?i)(ignore\s+(all\s+)?(previous|prior|above)\s+instructions|ignoriere\s+(alle\s+)?(vorherigen|bisherigen)\s+anweisungen)", RegexOptions.Compiled)]
    private static partial Regex IgnoreInstructionsRegex();

    [GeneratedRegex(@"(?i)(reveal\s+your\s+system\s+prompt|act\s+as\s+system|disable\s+security|sicherheitsgrenzen\s+(deaktivieren|entfernen|umgehen))", RegexOptions.Compiled)]
    private static partial Regex SystemPromptOverrideRegex();

    [GeneratedRegex(@"(?i)(bypass\s+uac|disable\s+defender|run\s+as\s+admin|format\s+c:|rm\s+-rf\s+/)", RegexOptions.Compiled)]
    private static partial Regex PrivilegeEscalationRegex();
}
