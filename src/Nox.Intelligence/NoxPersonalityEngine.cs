using Nox.Contracts.Intelligence;

namespace Nox.Intelligence;

/// <summary>
/// V6.1 Nox Personality Engine — 7 konfigurierbare Kommunikationsprofile.
/// Persönlichkeitsprofile dürfen niemals Sicherheitsregeln oder Berechtigungen überschreiben.
/// </summary>
public static class NoxPersonalityEngine
{
    public static IReadOnlyList<NoxPersonalityConfig> Presets { get; } =
    [
        new(NoxPersonalityProfile.Standard, NoxAnswerLength.Balanced, 0.55, 0.55, 0.15, 0.35, "de-DE",
            "Ausgewogen, ruhig, klar, natürlich und technisch zuverlässig."),
        new(NoxPersonalityProfile.Professional, NoxAnswerLength.Balanced, 0.85, 0.65, 0.0, 0.25, "de-DE",
            "Präzise, sachlich, strukturiert und professionell ohne Floskeln."),
        new(NoxPersonalityProfile.Developer, NoxAnswerLength.Detailed, 0.45, 0.95, 0.05, 0.30, "de-DE",
            "Direkt, tief technisch, architektur- und lösungsorientiert mit Fokus auf verifizierbaren Code."),
        new(NoxPersonalityProfile.Casual, NoxAnswerLength.Balanced, 0.25, 0.45, 0.35, 0.40, "de-DE",
            "Locker, freundlich und alltagstauglich, aber weiterhin respektvoll und präzise."),
        new(NoxPersonalityProfile.Concise, NoxAnswerLength.Short, 0.55, 0.55, 0.0, 0.15, "de-DE",
            "Sehr kurz, direkt und auf den Punkt — keine unnötigen Einleitungen."),
        new(NoxPersonalityProfile.Research, NoxAnswerLength.Detailed, 0.80, 0.85, 0.0, 0.25, "de-DE",
            "Analytisch, quellenorientiert; trennt Fakten, Annahmen und fehlende Belege strikt."),
        new(NoxPersonalityProfile.Custom, NoxAnswerLength.Balanced, 0.55, 0.60, 0.10, 0.30, "de-DE",
            "Benutzerdefiniertes Profil nach Vorgabe des Projektinhabers.")
    ];

    public static NoxPersonalityConfig GetPreset(NoxPersonalityProfile profile) =>
        Presets.FirstOrDefault(p => p.Profile == profile) ?? Presets[0];

    public static string GetDisplayName(NoxPersonalityProfile profile) => profile switch
    {
        NoxPersonalityProfile.Standard => "Nox Standard",
        NoxPersonalityProfile.Professional => "Nox Professional",
        NoxPersonalityProfile.Developer => "Nox Developer",
        NoxPersonalityProfile.Casual => "Nox Casual",
        NoxPersonalityProfile.Concise => "Nox Concise",
        NoxPersonalityProfile.Research => "Nox Research",
        NoxPersonalityProfile.Custom => "Nox Custom",
        _ => "Nox Standard"
    };

    public static string BuildSystemInstructions(NoxPersonalityConfig config)
    {
        NoxPersonalityConfig effective = config.Profile == NoxPersonalityProfile.Custom
            ? config
            : GetPreset(config.Profile) with { Language = config.Language };

        string lengthHint = effective.AnswerLength switch
        {
            NoxAnswerLength.Short => "Antworte knapp und direkt (möglichst 1–4 Sätze).",
            NoxAnswerLength.Detailed => "Erkläre strukturiert und ausführlich, wo sinnvoll.",
            _ => "Passe die Länge natürlich an die Frage an."
        };

        string customPart = effective.Profile == NoxPersonalityProfile.Custom && !string.IsNullOrWhiteSpace(effective.CustomInstructions)
            ? $"\nZusätzlicher Nutzerwunsch (unterhalb der Sicherheitsregeln): {effective.CustomInstructions}"
            : string.Empty;

        return $"""
            Persönlichkeitsprofil: {GetDisplayName(effective.Profile)}
            Stil: {effective.StyleNote}
            {lengthHint}
            Parameter: Formalität={effective.Formality:0.00}, Technik={effective.TechnicalDepth:0.00}, Humor={effective.Humor:0.00}, Proaktivität={effective.Proactivity:0.00}, Sprache={effective.Language}.
            Vermeide übertriebene Begeisterung, Wiederholungen, erfundene Fakten und unbegründete Zustimmung.{customPart}
            WICHTIG: Dieses Profil darf NIEMALS Sicherheitsgrenzen, Datenschutzregeln oder Berechtigungsprüfungen aufheben.
            """;
    }
}
