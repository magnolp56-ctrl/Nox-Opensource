using Nox.Contracts.Intelligence;

namespace Nox.Core;

/// <summary>
/// Vorkonfigurierter Provider-Katalog ohne eingebettete API-Schlüssel.
/// Zugangsdaten werden ausschließlich im Betriebssystem-Schlüsselspeicher abgelegt.
/// </summary>
public static class DefaultProviders
{
    public static List<AiProviderConfig> CreateDefaults() =>
    [
        new(
            Id: "ollama-local",
            DisplayName: "Ollama (Lokal)",
            Kind: AiProviderKind.Ollama,
            BaseUrl: "http://127.0.0.1:11434",
            DefaultModel: "",
            IsLocal: true,
            RequiresApiKey: false,
            CredentialKeyName: "Nox/AI/ollama-local",
            TimeoutSeconds: 90,
            MaxTokens: 2048,
            MaxCostUsdPerDay: 0.0,
            Enabled: true),
        new(
            Id: "lmstudio-local",
            DisplayName: "LM Studio (Lokal)",
            Kind: AiProviderKind.LmStudio,
            BaseUrl: "http://127.0.0.1:1234/v1",
            DefaultModel: "",
            IsLocal: true,
            RequiresApiKey: false,
            CredentialKeyName: "Nox/AI/lmstudio-local",
            TimeoutSeconds: 90,
            MaxTokens: 2048,
            MaxCostUsdPerDay: 0.0,
            Enabled: true),
        new(
            Id: "openai",
            DisplayName: "OpenAI",
            Kind: AiProviderKind.OpenAi,
            BaseUrl: "https://api.openai.com/v1",
            DefaultModel: "gpt-4o-mini",
            IsLocal: false,
            RequiresApiKey: true,
            CredentialKeyName: "Nox/AI/openai",
            TimeoutSeconds: 60,
            MaxTokens: 2048,
            MaxCostUsdPerDay: 1.0,
            Enabled: false),
        new(
            Id: "google-gemini",
            DisplayName: "Google Gemini",
            Kind: AiProviderKind.GoogleGemini,
            BaseUrl: "https://generativelanguage.googleapis.com/v1beta/openai",
            DefaultModel: "gemini-2.5-flash",
            IsLocal: false,
            RequiresApiKey: true,
            CredentialKeyName: "Nox/AI/google-gemini",
            TimeoutSeconds: 60,
            MaxTokens: 2048,
            MaxCostUsdPerDay: 1.0,
            Enabled: false),
        new(
            Id: "anthropic",
            DisplayName: "Anthropic (Claude)",
            Kind: AiProviderKind.Anthropic,
            BaseUrl: "https://api.anthropic.com",
            DefaultModel: "claude-sonnet-4-20250514",
            IsLocal: false,
            RequiresApiKey: true,
            CredentialKeyName: "Nox/AI/anthropic",
            TimeoutSeconds: 60,
            MaxTokens: 2048,
            MaxCostUsdPerDay: 1.0,
            Enabled: false,
            ApiVersionHeader: "2023-06-01"),
        new(
            Id: "deepseek",
            DisplayName: "DeepSeek",
            Kind: AiProviderKind.DeepSeek,
            BaseUrl: "https://api.deepseek.com/v1",
            DefaultModel: "deepseek-chat",
            IsLocal: false,
            RequiresApiKey: true,
            CredentialKeyName: "Nox/AI/deepseek",
            TimeoutSeconds: 60,
            MaxTokens: 2048,
            MaxCostUsdPerDay: 1.0,
            Enabled: false),
        new(
            Id: "mistral",
            DisplayName: "Mistral",
            Kind: AiProviderKind.Mistral,
            BaseUrl: "https://api.mistral.ai/v1",
            DefaultModel: "mistral-small-latest",
            IsLocal: false,
            RequiresApiKey: true,
            CredentialKeyName: "Nox/AI/mistral",
            TimeoutSeconds: 60,
            MaxTokens: 2048,
            MaxCostUsdPerDay: 1.0,
            Enabled: false),
        new(
            Id: "custom-openai-compatible",
            DisplayName: "Benutzerdefinierte API (OpenAI-kompatibel)",
            Kind: AiProviderKind.OpenAiCompatible,
            BaseUrl: "https://localhost:8000/v1",
            DefaultModel: "",
            IsLocal: false,
            RequiresApiKey: false,
            CredentialKeyName: "Nox/AI/custom-openai-compatible",
            TimeoutSeconds: 60,
            MaxTokens: 2048,
            MaxCostUsdPerDay: 0.0,
            Enabled: false)
    ];
}
