using Nox.Contracts.Intelligence;

namespace Nox.ApiHub;

/// <summary>
/// Erkennt KI-Anbieter anhand von Endpunkt-URL, Port, Pfad und optionalen Modellhinweisen.
/// Ein API-Schlüssel allein wird ausdrücklich NICHT als verlässliche Anbieteridentifikation genutzt.
/// </summary>
public static class ProviderDetector
{
    public static AiProviderKind Detect(string? baseUrl, IEnumerable<string>? modelIds = null)
    {
        if (!string.IsNullOrWhiteSpace(baseUrl) && Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out Uri? uri))
        {
            string host = uri.Host.ToLowerInvariant();
            string path = uri.AbsolutePath.ToLowerInvariant();

            if (host.Contains("api.openai.com", StringComparison.Ordinal))
            {
                return AiProviderKind.OpenAi;
            }

            if (host.Contains("generativelanguage.googleapis.com", StringComparison.Ordinal))
            {
                return AiProviderKind.GoogleGemini;
            }

            if (host.Contains("api.anthropic.com", StringComparison.Ordinal))
            {
                return AiProviderKind.Anthropic;
            }

            if (host.Contains("api.deepseek.com", StringComparison.Ordinal))
            {
                return AiProviderKind.DeepSeek;
            }

            if (host.Contains("api.mistral.ai", StringComparison.Ordinal))
            {
                return AiProviderKind.Mistral;
            }

            if ((uri.IsLoopback || host is "localhost" or "127.0.0.1") && uri.Port == 11434)
            {
                return AiProviderKind.Ollama;
            }

            if ((uri.IsLoopback || host is "localhost" or "127.0.0.1") && uri.Port == 1234)
            {
                return AiProviderKind.LmStudio;
            }

            if (path.Contains("/api/chat", StringComparison.Ordinal) || path.Contains("/api/tags", StringComparison.Ordinal))
            {
                return AiProviderKind.Ollama;
            }

            if (path.EndsWith("/v1", StringComparison.Ordinal) || path.Contains("/v1/", StringComparison.Ordinal))
            {
                return AiProviderKind.OpenAiCompatible;
            }
        }

        if (modelIds is not null)
        {
            List<string> ids = modelIds.Select(m => m.ToLowerInvariant()).ToList();
            if (ids.Any(m => m.StartsWith("claude-", StringComparison.Ordinal)))
            {
                return AiProviderKind.Anthropic;
            }

            if (ids.Any(m => m.StartsWith("gemini-", StringComparison.Ordinal)))
            {
                return AiProviderKind.GoogleGemini;
            }

            if (ids.Any(m => m.StartsWith("deepseek-", StringComparison.Ordinal)))
            {
                return AiProviderKind.DeepSeek;
            }

            if (ids.Any(m => m.StartsWith("mistral-", StringComparison.Ordinal)))
            {
                return AiProviderKind.Mistral;
            }
        }

        return AiProviderKind.Unknown;
    }

    public static ProviderCapabilities InferCapabilities(AiProviderKind kind) => kind switch
    {
        AiProviderKind.OpenAi => new(true, true, true, true, false),
        AiProviderKind.GoogleGemini => new(true, true, true, true, false),
        AiProviderKind.Anthropic => new(true, true, false, false, false),
        AiProviderKind.DeepSeek => new(true, true, true, true, false),
        AiProviderKind.Mistral => new(true, true, true, true, false),
        AiProviderKind.Ollama => new(true, true, true, true, true),
        AiProviderKind.LmStudio => new(true, true, true, true, true),
        AiProviderKind.OfflineDiagnostic => new(true, true, false, false, true),
        _ => new(true, false, false, true, false)
    };
}
