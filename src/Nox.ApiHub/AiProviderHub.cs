using Nox.Contracts;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Security;
using Nox.Core;

namespace Nox.ApiHub;

/// <summary>
/// Zentraler Hub für Provider-Auswahl, Validierung, Netzwerk-/Datenschutzregeln und Fallback-Routing.
/// </summary>
public sealed class AiProviderHub : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly ICredentialStore _credentialStore;
    public UsageTracker Usage { get; }

    public AiProviderHub(ICredentialStore credentialStore, HttpClient? httpClient = null, UsageTracker? usageTracker = null)
    {
        _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));
        _ownsHttpClient = httpClient is null;
        // Sicherheitshärtung: AllowAutoRedirect = false verhindert, dass API-Schlüssel bei HTTP-Redirects an fremde Hosts weitergeleitet werden.
        _httpClient = httpClient ?? new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectTimeout = TimeSpan.FromSeconds(10)
        });
        Usage = usageTracker ?? new UsageTracker();
    }

    public IAiProviderAdapter CreateAdapter(AiProviderConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.Kind switch
        {
            AiProviderKind.Ollama => new OllamaAdapter(config, _httpClient),
            AiProviderKind.Anthropic => new AnthropicAdapter(config, _httpClient, _credentialStore),
            _ => new OpenAiCompatibleAdapter(config, _httpClient, _credentialStore)
        };
    }

    public IReadOnlyList<AiProviderConfig> ResolveCandidateProviders(
        IEnumerable<AiProviderConfig> configured,
        string? preferredProviderId,
        NoxPrivacyMode privacyMode,
        NoxNetworkMode networkMode,
        int globalDailyTokenLimit = 0,
        double globalDailyCostLimitUsd = 0.0)
    {
        if (privacyMode == NoxPrivacyMode.OfflineNoApi || networkMode == NoxNetworkMode.Offline)
        {
            return [];
        }

        List<AiProviderConfig> eligible = configured
            .Where(p => p.Enabled)
            .Where(p => p.IsLocal || (privacyMode != NoxPrivacyMode.LocalFirst && networkMode == NoxNetworkMode.AllowApprovedCloud))
            .Where(p => Usage.IsWithinDailyLimit(p, globalDailyTokenLimit, globalDailyCostLimitUsd))
            .ToList();

        if (privacyMode == NoxPrivacyMode.LocalFirst && networkMode == NoxNetworkMode.AllowApprovedCloud)
        {
            // Im LocalFirst-Modus werden lokale Provider strikt bevorzugt.
            eligible = configured
                .Where(p => p.Enabled && Usage.IsWithinDailyLimit(p, globalDailyTokenLimit, globalDailyCostLimitUsd))
                .OrderByDescending(p => p.IsLocal)
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(preferredProviderId))
        {
            AiProviderConfig? preferred = eligible.FirstOrDefault(p => string.Equals(p.Id, preferredProviderId, StringComparison.OrdinalIgnoreCase));
            if (preferred is not null)
            {
                eligible.Remove(preferred);
                eligible.Insert(0, preferred);
            }
        }

        return eligible;
    }

    public async Task<ProviderValidationResult> ValidateProviderAsync(AiProviderConfig config, CancellationToken cancellationToken = default)
    {
        IAiProviderAdapter adapter = CreateAdapter(config);
        return await adapter.ValidateAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AiModelInfo>> DiscoverModelsAsync(AiProviderConfig config, CancellationToken cancellationToken = default)
    {
        IAiProviderAdapter adapter = CreateAdapter(config);
        return await adapter.DiscoverModelsAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }
}
