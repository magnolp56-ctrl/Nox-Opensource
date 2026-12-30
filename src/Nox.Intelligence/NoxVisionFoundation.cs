using Nox.Contracts.Intelligence;

namespace Nox.Intelligence;

/// <summary>
/// V6.1 Optionale Vision-Grundlage: verhindert vorgetäuschte Bilderkennung,
/// verlangt explizite Nutzerfreigabe und prüft, ob das aktive Modell Bilder unterstützt.
/// </summary>
public static class NoxVisionFoundation
{
    public static bool ModelSupportsVision(string? modelName)
    {
        if (string.IsNullOrWhiteSpace(modelName)) return false;
        string lower = modelName.ToLowerInvariant();
        return lower.Contains("vision") || lower.Contains("gpt-4o") || lower.Contains("gpt-4.1") ||
               lower.Contains("gemini") || lower.Contains("claude-3") || lower.Contains("claude-sonnet") ||
               lower.Contains("llava") || lower.Contains("qwen2.5-vl") || lower.Contains("minicpm-v");
    }

    public static NoxVisionValidationResult ValidateRequest(NoxVisionRequest request, bool visionEnabled, string? activeModel)
    {
        bool supports = ModelSupportsVision(activeModel);
        if (!visionEnabled)
            return new NoxVisionValidationResult(false, "Bildschirm-/Bildkontext ist in den Einstellungen deaktiviert.", supports);
        if (!request.ExplicitlyConfirmedByUser)
            return new NoxVisionValidationResult(false, "Jede Bild- oder Bildschirmfreigabe erfordert eine ausdrückliche Bestätigung.", supports);
        if (!supports)
            return new NoxVisionValidationResult(false, $"Das aktive Modell („{activeModel ?? "Offline"}“) unterstützt keine Bildanalyse. Es wird keine Bilderkennung vorgetäuscht.", false);
        if (string.IsNullOrWhiteSpace(request.ImagePath) || !File.Exists(request.ImagePath))
            return new NoxVisionValidationResult(false, "Die ausgewählte Bilddatei wurde nicht gefunden.", true);

        return new NoxVisionValidationResult(true, "Explizit freigegebener Bildkontext validiert.", true);
    }
}
