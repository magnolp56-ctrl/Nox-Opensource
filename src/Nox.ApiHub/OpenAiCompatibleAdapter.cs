using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Security;
using Nox.Security;

namespace Nox.ApiHub;

/// <summary>
/// Adapter für OpenAI sowie OpenAI-kompatible APIs (Gemini Compat, DeepSeek, Mistral, LM Studio, Custom).
/// </summary>
public sealed class OpenAiCompatibleAdapter : IAiProviderAdapter
{
    private readonly HttpClient _httpClient;
    private readonly ICredentialStore _credentialStore;

    public OpenAiCompatibleAdapter(AiProviderConfig config, HttpClient httpClient, ICredentialStore credentialStore)
    {
        Config = config ?? throw new ArgumentNullException(nameof(config));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));
        Capabilities = ProviderDetector.InferCapabilities(config.Kind);
    }

    public AiProviderConfig Config { get; }
    public ProviderCapabilities Capabilities { get; }

    public async Task<ProviderValidationResult> ValidateAsync(CancellationToken cancellationToken = default)
    {
        if (!InputValidator.TryValidateProviderEndpoint(Config.BaseUrl, Config.IsLocal, out Uri? _, out string error))
        {
            return new ProviderValidationResult(false, Config.Kind, error, false, [], Capabilities);
        }

        string? key = await _credentialStore.GetSecretAsync(Config.CredentialKeyName, cancellationToken).ConfigureAwait(false);
        if (Config.RequiresApiKey && string.IsNullOrWhiteSpace(key))
        {
            return new ProviderValidationResult(false, Config.Kind, "API-Schlüssel fehlt im Betriebssystem-Schlüsselspeicher.", false, [], Capabilities);
        }

        try
        {
            IReadOnlyList<AiModelInfo> models = await DiscoverModelsAsync(cancellationToken).ConfigureAwait(false);
            AiProviderKind detected = ProviderDetector.Detect(Config.BaseUrl, models.Select(m => m.Id));
            if (detected == AiProviderKind.Unknown)
            {
                detected = Config.Kind;
            }

            return new ProviderValidationResult(
                IsValid: true,
                DetectedKind: detected,
                Message: models.Count > 0
                    ? $"Verbindung erfolgreich ({models.Count} Modelle erkannt)."
                    : "Endpunkt erreichbar, jedoch keine Modelle gelistet.",
                EndpointReachable: true,
                DiscoveredModels: models,
                Capabilities: ProviderDetector.InferCapabilities(detected));
        }
        catch (Exception ex)
        {
            return new ProviderValidationResult(
                IsValid: false,
                DetectedKind: ProviderDetector.Detect(Config.BaseUrl),
                Message: SecretRedactor.Redact($"Verbindung fehlgeschlagen: {ex.Message}"),
                EndpointReachable: false,
                DiscoveredModels: [],
                Capabilities: Capabilities);
        }
    }

    public async Task<IReadOnlyList<AiModelInfo>> DiscoverModelsAsync(CancellationToken cancellationToken = default)
    {
        if (!InputValidator.TryValidateProviderEndpoint(Config.BaseUrl, Config.IsLocal, out Uri? baseUri, out string error))
        {
            throw new InvalidOperationException(error);
        }

        string url = baseUri!.ToString().TrimEnd('/') + "/models";
        using HttpRequestMessage req = new(HttpMethod.Get, url);
        await AttachAuthAsync(req, cancellationToken).ConfigureAwait(false);

        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(Config.TimeoutSeconds, 5, 180)));

        using HttpResponseMessage resp = await _httpClient.SendAsync(req, cts.Token).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();

        string json = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
        using JsonDocument doc = JsonDocument.Parse(json);
        List<AiModelInfo> models = [];
        if (doc.RootElement.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in data.EnumerateArray())
            {
                if (item.TryGetProperty("id", out JsonElement idEl) && idEl.ValueKind == JsonValueKind.String)
                {
                    string id = idEl.GetString()!;
                    models.Add(new AiModelInfo(id, id, Config.Id, Capabilities.SupportsToolCalling, Capabilities.SupportsStreaming));
                }
            }
        }

        return models;
    }

    public async IAsyncEnumerable<ChatChunk> StreamChatAsync(
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!InputValidator.TryValidateProviderEndpoint(Config.BaseUrl, Config.IsLocal, out Uri? baseUri, out string error))
        {
            yield return new ChatChunk(string.Empty, true, ErrorMessage: error);
            yield break;
        }

        string url = baseUri!.ToString().TrimEnd('/') + "/chat/completions";
        var messages = new List<object>();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        {
            messages.Add(new { role = "system", content = request.SystemPrompt });
        }

        foreach (ChatMessage msg in request.Messages)
        {
            messages.Add(new
            {
                role = msg.Role.ToString().ToLowerInvariant(),
                content = msg.Content
            });
        }

        var payload = new Dictionary<string, object?>
        {
            ["model"] = string.IsNullOrWhiteSpace(request.Model) ? Config.DefaultModel : request.Model,
            ["messages"] = messages,
            ["temperature"] = request.Temperature,
            ["max_tokens"] = Math.Clamp(request.MaxTokens, 64, Math.Max(64, Config.MaxTokens)),
            ["stream"] = request.Stream
        };

        using HttpRequestMessage httpReq = new(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        await AttachAuthAsync(httpReq, cancellationToken).ConfigureAwait(false);

        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(Config.TimeoutSeconds, 10, 300)));

        HttpResponseMessage? resp = null;
        string? sendError = null;
        try
        {
            resp = await _httpClient.SendAsync(
                httpReq,
                request.Stream ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead,
                cts.Token).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                string body = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                sendError = SecretRedactor.Redact($"HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase}): {body}");
            }
        }
        catch (Exception ex)
        {
            sendError = SecretRedactor.Redact(ex.Message);
        }

        if (sendError is not null || resp is null)
        {
            resp?.Dispose();
            yield return new ChatChunk(string.Empty, true, ErrorMessage: sendError ?? "Unbekannter Verbindungsfehler.");
            yield break;
        }

        using (resp)
        {
            if (!request.Stream)
            {
                string full = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                string text;
                int? pt = null, ct = null;
                string? parseError = null;
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(full);
                    if (doc.RootElement.TryGetProperty("choices", out JsonElement choices) &&
                        choices.ValueKind == JsonValueKind.Array &&
                        choices.GetArrayLength() > 0 &&
                        choices[0].TryGetProperty("message", out JsonElement msgEl) &&
                        msgEl.TryGetProperty("content", out JsonElement contentEl) &&
                        contentEl.ValueKind == JsonValueKind.String)
                    {
                        text = contentEl.GetString() ?? string.Empty;
                    }
                    else
                    {
                        text = string.Empty;
                        parseError = "Antwort enthält keinen Textinhalt (leeres choices/content-Feld).";
                    }

                    if (doc.RootElement.TryGetProperty("usage", out JsonElement usage) && usage.ValueKind == JsonValueKind.Object)
                    {
                        if (usage.TryGetProperty("prompt_tokens", out JsonElement pEl) && pEl.TryGetInt32(out int pVal)) pt = pVal;
                        if (usage.TryGetProperty("completion_tokens", out JsonElement cEl) && cEl.TryGetInt32(out int cVal)) ct = cVal;
                    }
                }
                catch (JsonException ex)
                {
                    text = string.Empty;
                    parseError = SecretRedactor.Redact($"Ungültige JSON-Antwort: {ex.Message}");
                }

                yield return new ChatChunk(text, true, PromptTokens: pt, CompletionTokens: ct, FinishReason: parseError is null ? "stop" : "error", ErrorMessage: parseError);
                yield break;
            }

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
                if (data == "[DONE]")
                {
                    yield return new ChatChunk(string.Empty, true, FinishReason: "stop");
                    yield break;
                }

                if (string.IsNullOrEmpty(data))
                {
                    continue;
                }

                string? deltaText = null;
                string? finish = null;
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(data);
                    if (doc.RootElement.TryGetProperty("choices", out JsonElement choices) &&
                        choices.GetArrayLength() > 0)
                    {
                        JsonElement first = choices[0];
                        if (first.TryGetProperty("delta", out JsonElement delta) &&
                            delta.TryGetProperty("content", out JsonElement contentEl) &&
                            contentEl.ValueKind == JsonValueKind.String)
                        {
                            deltaText = contentEl.GetString();
                        }

                        if (first.TryGetProperty("finish_reason", out JsonElement frEl) &&
                            frEl.ValueKind == JsonValueKind.String)
                        {
                            finish = frEl.GetString();
                        }
                    }
                }
                catch (JsonException)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(deltaText))
                {
                    yield return new ChatChunk(deltaText, false, FinishReason: finish);
                }
            }

            yield return new ChatChunk(string.Empty, true, FinishReason: "eof");
        }
    }

    private async Task AttachAuthAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string? apiKey = await _credentialStore.GetSecretAsync(Config.CredentialKeyName, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }
    }
}
