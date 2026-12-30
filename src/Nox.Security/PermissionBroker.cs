using System.Collections.Concurrent;
using Nox.Contracts;
using Nox.Contracts.Security;

namespace Nox.Security;

public sealed class InMemoryAuditSink : IAuditSink
{
    private readonly int _maxEntries;
    private readonly ConcurrentQueue<AuditEntry> _entries = new();

    public InMemoryAuditSink(int maxEntries = 500)
    {
        _maxEntries = Math.Max(50, maxEntries);
    }

    public void Record(AuditEntry entry)
    {
        _entries.Enqueue(entry);
        while (_entries.Count > _maxEntries && _entries.TryDequeue(out _))
        {
        }
    }

    public IReadOnlyList<AuditEntry> GetRecent(int maxCount = 100)
    {
        int take = Math.Clamp(maxCount, 1, _maxEntries);
        return _entries.Reverse().Take(take).ToList();
    }
}

/// <summary>
/// Deterministischer Permission Broker (Level 0–5, inkl. Session-Grants & Widerruf).
/// Sicherheitsentscheidungen werden niemals an ein Sprachmodell delegiert.
/// Level 5 (Restricted) wird ausnahmslos blockiert — auch bei userConfirmed=true!
/// </summary>
public sealed class PermissionBroker : IPermissionBroker
{
    private readonly IAuditSink _auditSink;
    private readonly ConcurrentDictionary<string, PermissionLevel> _sessionGrants = new(StringComparer.OrdinalIgnoreCase);

    public PermissionBroker(IAuditSink auditSink)
    {
        _auditSink = auditSink ?? throw new ArgumentNullException(nameof(auditSink));
    }

    public void GrantForSession(string actionId, PermissionLevel maxLevel)
    {
        if (maxLevel >= PermissionLevel.Level5Restricted) return;
        _sessionGrants[actionId] = maxLevel;
    }

    public bool RevokeSessionGrant(string actionId) => _sessionGrants.TryRemove(actionId, out _);

    public IReadOnlyDictionary<string, PermissionLevel> GetSessionGrants() =>
        new Dictionary<string, PermissionLevel>(_sessionGrants, StringComparer.OrdinalIgnoreCase);

    public PermissionDecision Evaluate(PermissionRequest request, PermissionLevel grantedCeiling, bool userConfirmed = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // Level 5 (Restricted): Verstößt gegen Sicherheitsarchitektur/Systemgrenzen — niemals erlaubbar!
        if (request.RequiredLevel >= PermissionLevel.Level5Restricted)
        {
            var restricted = new PermissionDecision(
                IsAllowed: false,
                EffectiveLevel: request.RequiredLevel,
                Reason: "Aktion ist durch die Sicherheitsarchitektur dauerhaft gesperrt (Level 5 Restricted).",
                RequiresUserConfirmation: false,
                TimestampUtc: now);
            Log(request, restricted);
            return restricted;
        }

        // Nicht vertrauenswürdige Quellen (z. B. Webseiten) dürfen niemals Aktionen ab Level 2 ausführen.
        if (request.IsUntrustedOrigin && request.RequiredLevel >= PermissionLevel.Level2AuthorizedFileOrApp)
        {
            var denied = new PermissionDecision(
                IsAllowed: false,
                EffectiveLevel: request.RequiredLevel,
                Reason: "Nicht vertrauenswürdige Quelle darf keine Aktionen ab Level 2 auslösen.",
                RequiresUserConfirmation: false,
                TimestampUtc: now);
            Log(request, denied);
            return denied;
        }

        PermissionLevel effectiveCeiling = grantedCeiling;
        if (_sessionGrants.TryGetValue(request.ActionId, out PermissionLevel sessionGrant) && sessionGrant > effectiveCeiling)
        {
            effectiveCeiling = sessionGrant;
        }

        // Level 3 & 4 erfordern immer eine ausdrückliche Benutzerbestätigung.
        if (request.RequiredLevel >= PermissionLevel.Level3ConfirmableSystemChange && !userConfirmed)
        {
            var needsConfirm = new PermissionDecision(
                IsAllowed: false,
                EffectiveLevel: request.RequiredLevel,
                Reason: $"Aktion erfordert ausdrückliche Freigabe ({request.RequiredLevel}).",
                RequiresUserConfirmation: true,
                TimestampUtc: now);
            Log(request, needsConfirm);
            return needsConfirm;
        }

        // Keine automatische Rechteerweiterung über das freigegebene Niveau hinaus.
        if (request.RequiredLevel > effectiveCeiling && !userConfirmed)
        {
            var overCeiling = new PermissionDecision(
                IsAllowed: false,
                EffectiveLevel: request.RequiredLevel,
                Reason: $"Angeforderte Berechtigung ({request.RequiredLevel}) überschreitet das freigegebene Maximum ({effectiveCeiling}).",
                RequiresUserConfirmation: request.RequiredLevel <= PermissionLevel.Level2AuthorizedFileOrApp,
                TimestampUtc: now);
            Log(request, overCeiling);
            return overCeiling;
        }

        var allowed = new PermissionDecision(
            IsAllowed: true,
            EffectiveLevel: request.RequiredLevel,
            Reason: "Freigegeben gemäß Sicherheitsmodell.",
            RequiresUserConfirmation: false,
            TimestampUtc: now);
        Log(request, allowed);
        return allowed;
    }

    public IReadOnlyList<AuditEntry> GetRecentAuditEntries(int maxCount = 100) =>
        _auditSink.GetRecent(maxCount);

    private void Log(PermissionRequest request, PermissionDecision decision)
    {
        string detail = SecretRedactor.Redact(
            $"{request.Description} | Target={request.TargetResource ?? "-"} | {decision.Reason}");

        _auditSink.Record(new AuditEntry(
            Id: Guid.NewGuid().ToString("N")[..12],
            TimestampUtc: decision.TimestampUtc,
            Category: "Permission",
            ActionId: request.ActionId,
            Initiator: request.Initiator,
            Level: request.RequiredLevel,
            Allowed: decision.IsAllowed,
            Detail: detail));
    }
}
