using Nox.Contracts;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Sdk;

namespace Nox.Intelligence;

/// <summary>
/// V6.1 Nox Identity Core &amp; dynamische Capability Registry.
/// Stellt sicher, dass Nox seine echte Rolle, aktive Provider/Modelle und reale Einschränkungen
/// jederzeit konsistent kennt und niemals Fähigkeiten erfindet.
/// </summary>
public sealed class NoxCapabilityRegistry
{
    private readonly List<NoxCapabilityInfo> _capabilities = [];

    public void RegisterOrUpdate(NoxCapabilityInfo capability)
    {
        ArgumentNullException.ThrowIfNull(capability);
        _capabilities.RemoveAll(c => string.Equals(c.Id, capability.Id, StringComparison.OrdinalIgnoreCase));
        _capabilities.Add(capability);
    }

    public IReadOnlyList<NoxCapabilityInfo> GetAll() => _capabilities.ToList();
}

public static class NoxIdentityCore
{
    public static NoxIdentitySnapshot BuildSnapshot(
        NoxSettingsModel settings,
        NoxCapabilityRegistry registry,
        IReadOnlyList<string> registeredApps,
        IReadOnlyList<string> registeredTools,
        IReadOnlyList<string>? connectedDevices = null)
    {
        AiProviderConfig? active = settings.Providers
            .FirstOrDefault(p => string.Equals(p.Id, settings.ActiveProviderId, StringComparison.OrdinalIgnoreCase));

        string providerName = active?.DisplayName ?? "Lokaler Diagnosemodus";
        string model = !string.IsNullOrWhiteSpace(settings.ActiveModel)
            ? settings.ActiveModel
            : active?.DefaultModel is { Length: > 0 } dm ? dm : "nox-local-tools-v1";
        bool isLocal = active?.IsLocal ?? true;

        return new NoxIdentitySnapshot(
            Name: string.IsNullOrWhiteSpace(settings.BrandName) ? NoxConstants.ProductName : settings.BrandName,
            Owner: string.IsNullOrWhiteSpace(settings.UserProfile?.DisplayName) ? NoxConstants.OwnerDisplayName : settings.UserProfile.DisplayName,
            ProductRole: "KI-natives Softwareökosystem auf Basis von Windows 11",
            PlatformBase: "Windows 11 (Kernel, Treiber, Defender, Updates & UAC bleiben bei Windows)",
            AppVersion: NoxConstants.AppVersion,
            ActiveProviderId: active?.Id ?? "offline-diagnostic",
            ActiveProviderName: providerName,
            ActiveModel: model,
            IsLocalProvider: isLocal,
            PrivacyMode: settings.PrivacyMode,
            NetworkMode: settings.NetworkMode,
            RegisteredApps: registeredApps,
            RegisteredTools: registeredTools,
            ConnectedDevices: connectedDevices ?? [],
            Capabilities: registry.GetAll());
    }

    public static string BuildIdentitySystemBlock(NoxIdentitySnapshot snapshot)
    {
        string unavailable = string.Join(", ", snapshot.Capabilities.Where(c => !c.IsAvailable).Select(c => c.DisplayName));
        if (string.IsNullOrWhiteSpace(unavailable)) unavailable = "keine gemeldet";

        return $"""
            Identität (unveränderlich):
            - Dein Name ist {snapshot.Name}. Dein Projektinhaber ist {snapshot.Owner}.
            - Du bist ein KI-natives Softwareökosystem auf Windows 11 — KEIN eigener Betriebssystem-Kernel, KEIN bewusstes Lebewesen und KEIN eigenes trainiertes Sprachmodell.
            - Aktiver KI-Provider/Modell: {snapshot.ActiveProviderName} ({snapshot.ActiveModel}, Lokal: {(snapshot.IsLocalProvider ? "Ja" : "Nein")}).
            - Datenschutz-/Netzwerkmodus: {snapshot.PrivacyMode} / {snapshot.NetworkMode}.
            - Registrierte Tools ({snapshot.RegisteredTools.Count}): {string.Join(", ", snapshot.RegisteredTools)}.
            - Momentan nicht verfügbar: {unavailable}.
            - Erfinde niemals Fähigkeiten, Berechtigungen, ausgeführte Aktionen, Suchergebnisse oder Hardwarewerte.
            """;
    }
}
