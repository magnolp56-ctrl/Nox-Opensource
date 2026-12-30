namespace Nox.Intelligence;

public sealed record WakeWordCheckResult(bool Matched, string RemainderCommand, string Reason);

/// <summary>
/// V6.1 Transkriptbasierter Wake-Word-Matcher („Nox“ / „Hey Nox“) mit Cooldown &amp;
/// Empfindlichkeitsprüfung — ausschließlich auf nutzerausgelösten Transkripten.
/// </summary>
public sealed class WakeWordMatcher
{
    private DateTimeOffset _lastTriggerUtc = DateTimeOffset.MinValue;
    public TimeSpan Cooldown { get; set; } = TimeSpan.FromSeconds(4);

    public WakeWordCheckResult Evaluate(string transcript, double sensitivity = 0.65, DateTimeOffset? nowUtc = null)
    {
        DateTimeOffset now = nowUtc ?? DateTimeOffset.UtcNow;
        if (string.IsNullOrWhiteSpace(transcript))
            return new WakeWordCheckResult(false, "", "Leeres Transkript.");

        if (now - _lastTriggerUtc < Cooldown)
            return new WakeWordCheckResult(false, "", "Cooldown aktiv (Schutz vor Mehrfachauslösung).");

        string trimmed = transcript.Trim();
        string lower = trimmed.ToLowerInvariant();
        string[] prefixes = sensitivity >= 0.7 ? ["hey nox", "nox"] : ["hey nox", "hallo nox", "nox"];

        foreach (string prefix in prefixes)
        {
            if (lower == prefix)
            {
                _lastTriggerUtc = now;
                return new WakeWordCheckResult(true, "", $"Aktivierungswort „{prefix}“ erkannt.");
            }
            if (lower.StartsWith(prefix + " ", StringComparison.Ordinal) ||
                lower.StartsWith(prefix + ",", StringComparison.Ordinal) ||
                lower.StartsWith(prefix + ":", StringComparison.Ordinal))
            {
                _lastTriggerUtc = now;
                string rest = trimmed[(prefix.Length + 1)..].Trim();
                return new WakeWordCheckResult(true, rest, $"Aktivierungswort „{prefix}“ erkannt.");
            }
        }

        return new WakeWordCheckResult(false, trimmed, "Kein Aktivierungswort enthalten.");
    }
}

public enum VoiceCommandActionKind
{
    ForwardToAssistant,
    OpenApp,
    EnableGamingMode,
    EnableNightMode,
    CreateTask,
    StopAllAgents,
    OpenAgentsWorkspace,
    RequireConfirmation
}

public sealed record VoiceCommandDecision(
    VoiceCommandActionKind Kind,
    string Argument,
    string ConfirmationReason);

/// <summary>
/// V6.1 Sicherheitsrouter für Sprachbefehle.
/// Eine erkannte Stimme ist KEIN Identitäts- oder Berechtigungsnachweis!
/// Kritische Aktionen werden niemals allein per Sprache ausgelöst.
/// </summary>
public static class NoxVoiceConversationRouter
{
    private static readonly string[] CriticalKeywords =
    [
        "herunterfahren", "shutdown", "neustart", "restart", "formatier",
        "dauerhaft löschen", "datei löschen", "alles löschen", "abmelden",
        "installier", "deinstallier", "passwort", "überweis"
    ];

    public static VoiceCommandDecision Route(string transcript)
    {
        string trimmed = (transcript ?? string.Empty).Trim();
        string lower = trimmed.ToLowerInvariant();

        foreach (string kw in CriticalKeywords)
        {
            if (lower.Contains(kw, StringComparison.Ordinal))
            {
                return new VoiceCommandDecision(
                    VoiceCommandActionKind.RequireConfirmation,
                    trimmed,
                    $"Kritische Aktion erkannt („{kw}“). Sprachbefehle sind kein Identitätsnachweis — bitte explizit in der Oberfläche bestätigen.");
            }
        }

        if (lower.Contains("stoppe alle", StringComparison.Ordinal) && lower.Contains("agent", StringComparison.Ordinal))
            return new VoiceCommandDecision(VoiceCommandActionKind.StopAllAgents, "", "");

        if (lower.Contains("laufende aufgaben", StringComparison.Ordinal) || lower.Contains("laufenden aufgaben", StringComparison.Ordinal) || lower.Contains("coding-agent", StringComparison.Ordinal) || lower.Contains("entwicklungsplan", StringComparison.Ordinal) || (lower.Contains("analysier", StringComparison.Ordinal) && lower.Contains("projekt", StringComparison.Ordinal)))
            return new VoiceCommandDecision(VoiceCommandActionKind.OpenAgentsWorkspace, trimmed, "");

        if (lower.Contains("gaming-modus") || lower.Contains("gaming modus"))
            return new VoiceCommandDecision(VoiceCommandActionKind.EnableGamingMode, "on", "");

        if (lower.Contains("nachtmodus") || lower.Contains("night mode"))
            return new VoiceCommandDecision(VoiceCommandActionKind.EnableNightMode, "on", "");

        if (lower.StartsWith("öffne ", StringComparison.Ordinal) || lower.StartsWith("open ", StringComparison.Ordinal))
        {
            string target = trimmed[(trimmed.IndexOf(' ') + 1)..].Trim().TrimEnd('.', '!');
            if (!string.IsNullOrWhiteSpace(target))
                return new VoiceCommandDecision(VoiceCommandActionKind.OpenApp, target, "");
        }

        if (lower.StartsWith("erinnere mich", StringComparison.Ordinal) || lower.StartsWith("erstelle eine aufgabe", StringComparison.Ordinal))
            return new VoiceCommandDecision(VoiceCommandActionKind.CreateTask, trimmed, "");

        return new VoiceCommandDecision(VoiceCommandActionKind.ForwardToAssistant, trimmed, "");
    }
}
