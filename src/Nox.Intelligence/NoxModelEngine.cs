using Nox.Contracts;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Sdk;

namespace Nox.Intelligence;

public sealed record NoxModelProfileSpec(
    NoxModelProfile Profile,
    string DisplayName,
    string Description,
    double Temperature,
    int MaxTokens,
    bool PreferLocal,
    bool RequireToolSupport);

public sealed record NoxRoutingDecision(
    NoxModelProfile EffectiveProfile,
    AiProviderConfig? SelectedProvider,
    string EffectiveModel,
    string Reason,
    bool IsOfflineFallback);

/// <summary>
/// V6.0 Nox Model Engine & intelligentes, transparentes Routing.
/// Interne Profile erfinden niemals neue KI-Modelle, sondern steuern echte konfigurierte Adapter.
/// Keine stillen kostenpflichtigen Cloud-Wechsel im LocalFirst-/Offline-Modus!
/// </summary>
public static class NoxModelEngine
{
    public static IReadOnlyList<NoxModelProfileSpec> Profiles { get; } =
    [
        new(NoxModelProfile.NoxFast, "Nox Fast", "Kurze Antworten, geringe Latenz & niedriger Token-Verbrauch.", 0.3, 512, false, false),
        new(NoxModelProfile.NoxBalanced, "Nox Balanced", "Ausgewogene Qualität für alltägliche Aufgaben.", 0.4, 1536, false, false),
        new(NoxModelProfile.NoxAdvanced, "Nox Advanced", "Präzise Analyse, Architektur & Programmierung.", 0.2, 3072, false, true),
        new(NoxModelProfile.NoxMax, "Nox Max", "Maximale verfügbare Reasoning- & Kontextkapazität.", 0.2, 4096, false, true),
        new(NoxModelProfile.NoxLocal, "Nox Local", "Ausschließlich lokale Modelle (z. B. Ollama / LM Studio).", 0.3, 1536, true, false),
        new(NoxModelProfile.NoxResearch, "Nox Research", "Quellenorientierte Recherche mit strikter Fakten-Trennung.", 0.15, 2560, false, true)
    ];

    public static NoxModelProfileSpec GetSpec(NoxModelProfile profile) =>
        Profiles.FirstOrDefault(p => p.Profile == profile) ?? Profiles[1];

    public static NoxModelProfile ClassifyTask(string prompt, bool containsSensitiveLocalData = false)
    {
        if (containsSensitiveLocalData) return NoxModelProfile.NoxLocal;
        string lower = (prompt ?? string.Empty).ToLowerInvariant();
        if (lower.Contains("recherch") || lower.Contains("quelle") || lower.Contains("vergleich") || lower.Contains("fakten"))
            return NoxModelProfile.NoxResearch;
        if (lower.Contains("code") || lower.Contains("c#") || lower.Contains("debug") || lower.Contains("architektur") || lower.Contains("fehleranalyse"))
            return NoxModelProfile.NoxAdvanced;
        if (lower.Length <= 48)
            return NoxModelProfile.NoxFast;
        return NoxModelProfile.NoxBalanced;
    }

    public static NoxRoutingDecision SelectProvider(
        string prompt,
        NoxSettingsModel settings,
        IReadOnlyList<AiProviderConfig> eligibleCandidates,
        bool containsSensitiveLocalData = false)
    {
        NoxModelProfile profile = settings.AiAutoRoutingEnabled
            ? ClassifyTask(prompt, containsSensitiveLocalData)
            : settings.AiModelProfile;

        if (settings.PrivacyMode == NoxPrivacyMode.OfflineNoApi || settings.NetworkMode == NoxNetworkMode.Offline || eligibleCandidates.Count == 0)
        {
            return new NoxRoutingDecision(profile, null, "nox-local-tools-v1", "Offline-Diagnosemodus (kein externer oder lokaler LLM-Server aktiv).", IsOfflineFallback: true);
        }

        NoxModelProfileSpec spec = GetSpec(profile);
        List<AiProviderConfig> pool = eligibleCandidates.ToList();
        if (spec.PreferLocal || settings.PrivacyMode == NoxPrivacyMode.LocalFirst || containsSensitiveLocalData)
        {
            List<AiProviderConfig> locals = pool.Where(p => p.IsLocal).ToList();
            if (locals.Count > 0) pool = locals;
            else if (spec.PreferLocal || containsSensitiveLocalData)
            {
                return new NoxRoutingDecision(profile, null, "nox-local-tools-v1", "Kein lokaler Provider verfügbar — sensible Daten werden nicht an die Cloud gesendet.", IsOfflineFallback: true);
            }
        }

        AiProviderConfig chosen = pool.FirstOrDefault(p => string.Equals(p.Id, settings.ActiveProviderId, StringComparison.OrdinalIgnoreCase)) ?? pool[0];
        string model = string.Equals(chosen.Id, settings.ActiveProviderId, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(settings.ActiveModel)
            ? settings.ActiveModel
            : chosen.DefaultModel;

        string reason = $"{spec.DisplayName} → {chosen.DisplayName} ({(string.IsNullOrWhiteSpace(model) ? "Modell wählen" : model)})";
        return new NoxRoutingDecision(profile, chosen, model, reason, IsOfflineFallback: false);
    }

    public static string RecommendLocalModelForHardware(double totalRamGb)
    {
        if (totalRamGb <= 9.0) return "Empfehlung (~8 GB RAM): Modelle bis 3B Parameter (z. B. qwen2.5:3b oder llama3.2:3b) — hält Windows & Nox flüssig.";
        if (totalRamGb <= 18.0) return "Empfehlung (~16 GB RAM): Modelle bis 7B–8B Parameter (z. B. qwen2.5:7b).";
        return "Empfehlung (≥32 GB RAM): Modelle bis 14B+ Parameter möglich.";
    }
}
