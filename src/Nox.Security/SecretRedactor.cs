using System.Text.RegularExpressions;

namespace Nox.Security;

/// <summary>
/// Entfernt potenzielle API-Schlüssel, Bearer-Token und Geheimnisse aus Protokollen und Fehlermeldungen.
/// </summary>
public static partial class SecretRedactor
{
    public static string Redact(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        string result = OpenAiKeyRegex().Replace(input, "[REDACTED_KEY]");
        result = AnthropicKeyRegex().Replace(result, "[REDACTED_KEY]");
        result = GoogleKeyRegex().Replace(result, "[REDACTED_KEY]");
        result = GitHubTokenRegex().Replace(result, "[REDACTED_TOKEN]");
        result = AwsAccessKeyRegex().Replace(result, "[REDACTED_KEY]");
        result = SlackTokenRegex().Replace(result, "[REDACTED_TOKEN]");
        result = PrivateKeyBlockRegex().Replace(result, "[REDACTED_PRIVATE_KEY]");
        result = BearerRegex().Replace(result, "$1[REDACTED_TOKEN]");
        result = HeaderSecretRegex().Replace(result, "$1[REDACTED_SECRET]");
        return result;
    }

    [GeneratedRegex(@"\bsk-[A-Za-z0-9_\-]{16,}\b", RegexOptions.Compiled)]
    private static partial Regex OpenAiKeyRegex();

    [GeneratedRegex(@"\bsk-ant-[A-Za-z0-9_\-]{16,}\b", RegexOptions.Compiled)]
    private static partial Regex AnthropicKeyRegex();

    [GeneratedRegex(@"\bAIza[0-9A-Za-z_\-]{20,}\b", RegexOptions.Compiled)]
    private static partial Regex GoogleKeyRegex();

    [GeneratedRegex(@"\b(?:gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,})\b", RegexOptions.Compiled)]
    private static partial Regex GitHubTokenRegex();

    [GeneratedRegex(@"\bAKIA[0-9A-Z]{16}\b", RegexOptions.Compiled)]
    private static partial Regex AwsAccessKeyRegex();

    [GeneratedRegex(@"\bxox[baprs]-[A-Za-z0-9\-]{10,}\b", RegexOptions.Compiled)]
    private static partial Regex SlackTokenRegex();

    [GeneratedRegex(@"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----[\s\S]*?-----END [A-Z0-9 ]*PRIVATE KEY-----", RegexOptions.Compiled)]
    private static partial Regex PrivateKeyBlockRegex();

    [GeneratedRegex(@"(?i)(Bearer\s+)[A-Za-z0-9\-._~+/]+=*", RegexOptions.Compiled)]
    private static partial Regex BearerRegex();

    [GeneratedRegex(@"(?i)((?:x-api-key|x-goog-api-key|api[_-]?key|password|secret)\s*[:=]\s*)[""']?[^\s""',;]+", RegexOptions.Compiled)]
    private static partial Regex HeaderSecretRegex();
}
