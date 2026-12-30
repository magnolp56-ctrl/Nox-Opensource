namespace Nox.Contracts.Security;

public sealed record PermissionRequest(
    string ActionId,
    string Description,
    PermissionLevel RequiredLevel,
    string Initiator,
    string? TargetResource = null,
    bool IsUntrustedOrigin = false);

public sealed record PermissionDecision(
    bool IsAllowed,
    PermissionLevel EffectiveLevel,
    string Reason,
    bool RequiresUserConfirmation,
    DateTimeOffset TimestampUtc);

public sealed record AuditEntry(
    string Id,
    DateTimeOffset TimestampUtc,
    string Category,
    string ActionId,
    string Initiator,
    PermissionLevel Level,
    bool Allowed,
    string Detail);

public interface IPermissionBroker
{
    PermissionDecision Evaluate(PermissionRequest request, PermissionLevel grantedCeiling, bool userConfirmed = false);
    IReadOnlyList<AuditEntry> GetRecentAuditEntries(int maxCount = 100);
}

public interface IAuditSink
{
    void Record(AuditEntry entry);
    IReadOnlyList<AuditEntry> GetRecent(int maxCount = 100);
}

/// <summary>
/// Schnittstelle zum sicheren Betriebssystem-Schlüsselspeicher (z. B. Windows Credential Manager).
/// </summary>
public interface ICredentialStore
{
    bool IsAvailable { get; }
    Task SaveSecretAsync(string key, string secret, CancellationToken cancellationToken = default);
    Task<string?> GetSecretAsync(string key, CancellationToken cancellationToken = default);
    Task DeleteSecretAsync(string key, CancellationToken cancellationToken = default);
    Task<bool> HasSecretAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>
/// Optionale lokale Datenverschlüsselung für sensible Gedächtniseinträge (z. B. DPAPI).
/// </summary>
public interface ISecretProtector
{
    bool IsAvailable { get; }
    byte[] Protect(byte[] plaintext);
    byte[] Unprotect(byte[] ciphertext);
}
