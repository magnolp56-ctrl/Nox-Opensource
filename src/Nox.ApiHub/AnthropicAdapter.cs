using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Security;
using Nox.Security;

namespace Nox.ApiHub;

/// <summary>
/// Nativer Adapter für die Anthropic Messages API (/v1/messages) mit SSE-Streaming.
/// </summary>
public sealed class AnthropicAdapter : IAiProviderAdapter
{
    private readonly HttpClient _httpClient;
    private readonly ICredentialStore _credentialStore;

    public AnthropicAdapter(AiProviderConfig config, HttpClient httpClient, ICredentialStore credentialStore)
    {
        Config = config ?? throw new ArgumentNullException(nameof(config));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));
        Capabilities = ProviderDetector.InferCapabilities(AiProviderKind.Anthropic);
    }

    public AiProviderConfig Config { get; }
    public ProviderCapabilities Capabilities { get; }

    public async Task<ProviderValidationResult> ValidateAsync(CancellationToken cancellationToken = default)
    {
        if (!InputValidator.TryValidateProviderEndpoint(Config.BaseUrl, allowLocalHttp: false, out Uri? _, out string error))
        {
            return new ProviderValidationResult(false, AiProviderKind.Anthropic, error, false, [], Capabilities);
        }

        string? key = await _credentialStore.GetSecretAsync(Config.CredentialKeyName, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(key))
        {
            return new ProviderValidationResult(false, AiProviderKind.Anthropic, "Anthropic API-Schlüssel fehlt im Betriebssystem-Schlüsselspeicher.", false, [], Capabilities);
        }

        return new ProviderValidationResult(
            IsValid: true,
            DetectedKind: AiProviderKind.Anthropic,
            Message: "Endpunkt gültig und API-Schlüssel vorhanden (Anthropic erfordert keinen separaten /models-Aufruf).",
            EndpointReachable: false,
            DiscoveredModels:
            [
                new AiModelInfo(Config.DefaultModel, Config.DefaultModel, Config.Id, SupportsTools: true, SupportsStreaming: true)
            ],
            Capabilities: Capabilities);
    }

    public Task<IReadOnlyList<AiModelInfo>> DiscoverModelsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AiModelInfo>>([
            new AiModelInfo(Config.DefaultModel, Config.DefaultModel, Config.Id, SupportsTools: true, SupportsStreaming: true)
        ]);

    public async IAsyncEnumerable<ChatChunk> StreamChatAsync(
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!InputValidator.TryValidateProviderEndpoint(Config.BaseUrl, allowLocalHttp: false, out Uri? baseUri, out string error))
        {
            yield return new ChatChunk(string.Empty, true, ErrorMessage: error);
            yield break;
        }

        string? apiKey = await _credentialStore.GetSecretAsync(Config.CredentialKeyName, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            yield return new ChatChunk(string.Empty, true, ErrorMessage: "Anthropic API-Schlüssel fehlt im Betriebssystem-Schlüsselspeicher.");
            yield break;
        }

        var msgs = request.Messages
            .Where(m => m.Role is ChatRole.User or ChatRole.Assistant)
            .Select(m => new { role = m.Role == ChatRole.User ? "user" : "assistant", content = m.Content })
            .ToList();

        var body = new Dictionary<string, object?>
        {
            ["model"] = string.IsNullOrWhiteSpace(request.Model) ? Config.DefaultModel : request.Model,
            ["max_tokens"] = Math.Clamp(request.MaxTokens, 64, Math.Max(64, Config.MaxTokens)),
            ["messages"] = msgs,
            ["stream"] = true
        };
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        {
            body["system"] = request.SystemPrompt;
        }

        string url = baseUri!.ToString().TrimEnd('/') + "/v1/messages";
        using HttpRequestMessage req = new(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        req.Headers.Add("x-api-key", apiKey);
        req.Headers.Add("anthropic-version", Config.ApiVersionHeader ?? "2023-06-01");

        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(Config.TimeoutSeconds, 10, 300)));

        HttpResponseMessage? resp = null;
        string? sendError = null;
        try
        {
            resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                sendError = SecretRedactor.Redact($"Anthropic HTTP {(int)resp.StatusCode}: {await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false)}");
            }
        }
        catch (Exception ex)
        {
            sendError = SecretRedactor.Redact(ex.Message);
        }

        if (sendError is not null || resp is null)
        {
            resp?.Dispose();
            yield return new ChatChunk(string.Empty, true, ErrorMessage: sendError ?? "Anthropic nicht erreichbar.");
            yield break;
        }

        using (resp)
        {
            await using Stream stream = await resp.Content.ReadAsStreamAsync(cts.Token).ConfigureAwait(false);
            using StreamReader reader = new(stream);
            while (true)
            {
                string? line = await reader.ReadLineAsync(cts.Token).ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                if (!line.StartsWith("data:", StringComparison.Ordinal))
                {
                    continue;
                }

                string data = line["data:".Length..].Trim();
                if (string.IsNullOrEmpty(data))
                {
                    continue;
                }

                string? text = null;
                bool done = false;
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(data);
                    if (doc.RootElement.TryGetProperty("type", out JsonElement typeEl))
                    {
                        string? type = typeEl.GetString();
                        if (type == "content_block_delta" &&
                            doc.RootElement.TryGetProperty("delta", out JsonElement delta) &&
                            delta.TryGetProperty("text", out JsonElement textEl))
                        {
                            text = textEl.GetString();
                        }
                        else if (type == "message_stop")
                        {
                            done = true;
                        }
                    }
                }
                catch (JsonException)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(text))
                {
                    yield return new ChatChunk(text, false);
                }

                if (done)
                {
                    yield return new ChatChunk(string.Empty, true, FinishReason: "stop");
                    yield break;
                }
            }

            yield return new ChatChunk(string.Empty, true, FinishReason: "eof");
        }
    }
}
