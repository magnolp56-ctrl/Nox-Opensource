using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Nox.Contracts.Intelligence;
using Nox.Security;

namespace Nox.ApiHub;

/// <summary>
/// Nativer Adapter für Ollama (lokal, Standard: http://127.0.0.1:11434, kein API-Schlüssel erforderlich).
/// </summary>
public sealed class OllamaAdapter : IAiProviderAdapter
{
    private readonly HttpClient _httpClient;

    public OllamaAdapter(AiProviderConfig config, HttpClient httpClient)
    {
        Config = config ?? throw new ArgumentNullException(nameof(config));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        Capabilities = ProviderDetector.InferCapabilities(AiProviderKind.Ollama);
    }

    public AiProviderConfig Config { get; }
    public ProviderCapabilities Capabilities { get; }

    public async Task<ProviderValidationResult> ValidateAsync(CancellationToken cancellationToken = default)
    {
        if (!InputValidator.TryValidateProviderEndpoint(Config.BaseUrl, allowLocalHttp: true, out Uri? _, out string error))
        {
            return new ProviderValidationResult(false, AiProviderKind.Ollama, error, false, [], Capabilities);
        }

        try
        {
            IReadOnlyList<AiModelInfo> models = await DiscoverModelsAsync(cancellationToken).ConfigureAwait(false);
            return new ProviderValidationResult(
                IsValid: true,
                DetectedKind: AiProviderKind.Ollama,
                Message: models.Count > 0
                    ? $"Ollama erreichbar ({models.Count} lokale Modelle)."
                    : "Ollama erreichbar, aber noch kein Modell installiert (z. B. ollama pull qwen2.5:3b).",
                EndpointReachable: true,
                DiscoveredModels: models,
                Capabilities: Capabilities);
        }
        catch (Exception ex)
        {
            return new ProviderValidationResult(
                false,
                AiProviderKind.Ollama,
                SecretRedactor.Redact($"Ollama nicht erreichbar: {ex.Message}"),
                false,
                [],
                Capabilities);
        }
    }

    public async Task<IReadOnlyList<AiModelInfo>> DiscoverModelsAsync(CancellationToken cancellationToken = default)
    {
        if (!InputValidator.TryValidateProviderEndpoint(Config.BaseUrl, allowLocalHttp: true, out Uri? baseUri, out string error))
        {
            throw new InvalidOperationException(error);
        }

        string url = baseUri!.ToString().TrimEnd('/') + "/api/tags";
        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(Config.TimeoutSeconds, 3, 30)));

        using HttpResponseMessage resp = await _httpClient.GetAsync(url, cts.Token).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        string json = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);

        using JsonDocument doc = JsonDocument.Parse(json);
        List<AiModelInfo> result = [];
        if (doc.RootElement.TryGetProperty("models", out JsonElement models) && models.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in models.EnumerateArray())
            {
                if (item.TryGetProperty("name", out JsonElement nameEl) && nameEl.ValueKind == JsonValueKind.String)
                {
                    string name = nameEl.GetString()!;
                    result.Add(new AiModelInfo(name, name, Config.Id, SupportsTools: true, SupportsStreaming: true));
                }
            }
        }

        return result;
    }

    public async IAsyncEnumerable<ChatChunk> StreamChatAsync(
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!InputValidator.TryValidateProviderEndpoint(Config.BaseUrl, allowLocalHttp: true, out Uri? baseUri, out string error))
        {
            yield return new ChatChunk(string.Empty, true, ErrorMessage: error);
            yield break;
        }

        string url = baseUri!.ToString().TrimEnd('/') + "/api/chat";
        var messages = new List<object>();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        {
            messages.Add(new { role = "system", content = request.SystemPrompt });
        }

        foreach (ChatMessage msg in request.Messages)
        {
            messages.Add(new { role = msg.Role.ToString().ToLowerInvariant(), content = msg.Content });
        }

        string payload = JsonSerializer.Serialize(new
        {
            model = string.IsNullOrWhiteSpace(request.Model) ? Config.DefaultModel : request.Model,
            messages,
            stream = true
        });

        using HttpRequestMessage req = new(HttpMethod.Post, url)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };

        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(Config.TimeoutSeconds, 10, 300)));

        HttpResponseMessage? resp = null;
        string? sendError = null;
        try
        {
            resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                sendError = SecretRedactor.Redact($"Ollama HTTP {(int)resp.StatusCode}: {await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false)}");
            }
        }
        catch (Exception ex)
        {
            sendError = SecretRedactor.Redact(ex.Message);
        }

        if (sendError is not null || resp is null)
        {
            resp?.Dispose();
            yield return new ChatChunk(string.Empty, true, ErrorMessage: sendError ?? "Ollama nicht erreichbar.");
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

                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                string? delta = null;
                bool done = false;
                int? promptTokens = null;
                int? completionTokens = null;

                try
                {
                    using JsonDocument doc = JsonDocument.Parse(line);
                    if (doc.RootElement.TryGetProperty("message", out JsonElement msgEl) &&
                        msgEl.TryGetProperty("content", out JsonElement contentEl) &&
                        contentEl.ValueKind == JsonValueKind.String)
                    {
                        delta = contentEl.GetString();
                    }

                    if (doc.RootElement.TryGetProperty("done", out JsonElement doneEl) && doneEl.ValueKind == JsonValueKind.True)
                    {
                        done = true;
                        if (doc.RootElement.TryGetProperty("prompt_eval_count", out JsonElement pEl)) promptTokens = pEl.GetInt32();
                        if (doc.RootElement.TryGetProperty("eval_count", out JsonElement eEl)) completionTokens = eEl.GetInt32();
                    }
                }
                catch (JsonException)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(delta) || done)
                {
                    yield return new ChatChunk(delta ?? string.Empty, done, PromptTokens: promptTokens, CompletionTokens: completionTokens, FinishReason: done ? "stop" : null);
                }

                if (done)
                {
                    yield break;
                }
            }
        }
    }
}
