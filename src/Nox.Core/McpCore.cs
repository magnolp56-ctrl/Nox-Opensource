using System.Collections.Concurrent;
using System.Text.Json;
using Nox.Contracts;
using Nox.Contracts.Platform;
using Nox.Contracts.Security;
using Nox.Security;

namespace Nox.Core;

/// <summary>
/// V7.0 Nox MCP Core — Router (Namespace-Schutz), Policy Gateway (10-Stufen Default-Deny),
/// Inspector (automatische Redaktion) &amp; Observability mit Correlation IDs.
/// </summary>
public sealed class NoxMcpRouter
{
    private readonly ConcurrentDictionary<string, McpToolContract> _tools = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<McpToolContract> GetAllTools() => _tools.Values.OrderBy(t => t.ToolId).ToList();

    public bool TryRegister(McpToolContract contract, out string error)
    {
        error = string.Empty;
        ArgumentNullException.ThrowIfNull(contract);
        if (string.IsNullOrWhiteSpace(contract.ToolId))
        {
            error = "ToolId darf nicht leer sein.";
            return false;
        }

        // Externe Server dürfen native Nox-Namespaces niemals überschreiben!
        if (!contract.IsNative && contract.ToolId.StartsWith("nox.", StringComparison.OrdinalIgnoreCase))
        {
            error = $"Namenskonflikt-Schutz: Externes Werkzeug ‚{contract.ToolId}‘ darf den Namespace ‚nox.*‘ nicht nutzen.";
            return false;
        }

        if (_tools.TryGetValue(contract.ToolId, out McpToolContract? existing) && existing.IsNative && !contract.IsNative)
        {
            error = $"Externes Werkzeug ‚{contract.ToolId}‘ darf natives Werkzeug nicht überschreiben.";
            return false;
        }

        _tools[contract.ToolId] = contract;
        return true;
    }

    public McpToolContract? Resolve(string toolId) => _tools.TryGetValue(toolId, out McpToolContract? c) ? c : null;

    public void RegisterNativeReadOnlyCatalog()
    {
        const string inputSchema = """{"type":"object","properties":{},"additionalProperties":false}""";
        (string Id, string Desc, string OutputType)[] readOnly =
        [
            ("nox.system.get_info", "Liest Betriebssystem-, Architektur- und CPU-Metadaten.", "object"),
            ("nox.system.get_memory", "Liest Prozess- und GC-Speicherwerte.", "object"),
            ("nox.project.list", "Listet ausdrücklich autorisierte Nox-Projekte.", "array"),
            ("nox.project.get_status", "Zählt Projekte und Quelldateien im autorisierten Verzeichnis.", "object"),
            ("nox.diagnostics.get_health", "Prüft Explorer sowie das Vorhandensein von Einstellungen, Datenbank und Crash-Log.", "object"),
            ("nox.evolution.get_version", "Gibt Nox-Version, Vertrag und MCP-Protokollversion zurück.", "object"),
            ("nox.evolution.get_proposals", "Liefert Vorschläge aus der lokalen Quellcodeanalyse.", "array")
        ];

        foreach (var (id, desc, outputType) in readOnly)
        {
            TryRegister(new McpToolContract(
                id, "nox.native", "1.0.0", desc, inputSchema, JsonSerializer.Serialize(new { type = outputType }),
                PermissionLevel.Level0ReadInfo,
                McpToolFlags.ReadOnly | McpToolFlags.Idempotent | McpToolFlags.Reversible,
                TimeoutSeconds: 10, IsNative: true), out _);
        }
    }
}

public sealed class NoxMcpInspector
{
    private readonly Lock _gate = new();
    private readonly Queue<McpInspectorEvent> _events = new();
    public int MaxEvents { get; set; } = 200;

    public void Record(string correlationId, string sessionId, string actorId, string methodOrTool, bool allowed, long durationMs, string rawSummary)
    {
        string redacted = SecretRedactor.Redact(rawSummary ?? string.Empty);
        if (redacted.Length > 320) redacted = redacted[..320] + "…";
        var evt = new McpInspectorEvent(correlationId, sessionId, actorId, methodOrTool, allowed, durationMs, redacted, DateTimeOffset.UtcNow);
        lock (_gate)
        {
            _events.Enqueue(evt);
            while (_events.Count > MaxEvents) _events.Dequeue();
        }
    }

    public IReadOnlyList<McpInspectorEvent> GetRecent(int limit = 50)
    {
        lock (_gate) { return _events.Reverse().Take(Math.Clamp(limit, 1, MaxEvents)).ToList(); }
    }
}

public sealed class NoxMcpGateway
{
    private readonly NoxMcpRouter _router;
    private readonly IPermissionBroker _permissionBroker;
    private readonly NoxMcpInspector _inspector;

    public bool EmergencyStopActive { get; private set; }

    public NoxMcpGateway(NoxMcpRouter router, IPermissionBroker permissionBroker, NoxMcpInspector inspector)
    {
        _router = router;
        _permissionBroker = permissionBroker;
        _inspector = inspector;
    }

    public void SetEmergencyStop(bool active) => EmergencyStopActive = active;

    /// <summary>
    /// 10-Stufen-Prüfpfad (Default Deny):
    /// REQUEST → AUTH → SESSION → SCHEMA → POLICY → RESOURCE → APPROVAL → EXECUTION → OUTPUT → AUDIT
    /// </summary>
    public McpGatewayDecision Authorize(McpGatewayRequest request)
    {
        if (EmergencyStopActive)
            return Reject(request, "EMERGENCY_STOP", "EMERGENCY_STOP", "Globaler Emergency Stop ist aktiv.");

        // AUTH
        if (request.TrustLevel == McpTrustLevel.Blocked || string.IsNullOrWhiteSpace(request.ClientId))
            return Reject(request, "AUTH", "CLIENT_BLOCKED", "Client ist blockiert oder nicht authentifiziert.");

        // SESSION
        if (!request.SessionValid || string.IsNullOrWhiteSpace(request.SessionId))
            return Reject(request, "SESSION", "INVALID_SESSION", "MCP-Sitzung ist ungültig oder abgelaufen.");

        // SCHEMA / TOOL LOOKUP (Default Deny!)
        McpToolContract? contract = _router.Resolve(request.ToolId);
        if (contract is null)
            return Reject(request, "POLICY", "TOOL_NOT_FOUND", $"Default Deny: Unbekanntes Werkzeug ‚{request.ToolId}‘.");

        if (!IsValidJsonObject(request.ArgumentsJson))
            return Reject(request, "SCHEMA", "INVALID_SCHEMA", "Eingabeargumente sind kein gültiges JSON-Objekt.");

        // POLICY (Unverified darf maximal ReadOnly Level 0)
        if (request.TrustLevel == McpTrustLevel.Unverified && !contract.Flags.HasFlag(McpToolFlags.ReadOnly))
            return Reject(request, "POLICY", "UNVERIFIED_WRITE_DENIED", "Ungeprüfte Integration darf nur Read-Only-Werkzeuge aufrufen.");

        // PERMISSION BROKER & APPROVAL CHECK
        PermissionDecision perm = _permissionBroker.Evaluate(
            new PermissionRequest(
                ActionId: $"mcp-gw:{contract.ToolId}",
                Description: contract.Description,
                RequiredLevel: contract.RequiredPermission,
                Initiator: request.ClientId,
                TargetResource: request.ProjectId ?? "global",
                IsUntrustedOrigin: request.TrustLevel < McpTrustLevel.UserApproved),
            request.GrantedCeiling,
            request.UserConfirmed);

        if (!perm.IsAllowed)
            return Reject(request, "APPROVAL", perm.RequiresUserConfirmation ? "CONFIRMATION_REQUIRED" : "PERMISSION_DENIED", perm.Reason);

        _inspector.Record(request.CorrelationId, request.SessionId, request.ClientId, contract.ToolId, true, 0, "Autorisiert (Default-Deny passiert)");
        return new McpGatewayDecision(true, "AUTHORIZED", "OK", "Autorisiert.", contract);
    }

    public string ValidateAndRedactOutput(McpGatewayRequest request, string rawOutput, long durationMs)
    {
        string safe = SecretRedactor.Redact(rawOutput ?? string.Empty);
        _inspector.Record(request.CorrelationId, request.SessionId, request.ClientId, request.ToolId, true, durationMs, safe);
        return request.TrustLevel < McpTrustLevel.NativeTrusted
            ? PromptInjectionGuard.WrapUntrustedContent($"mcp:{request.ClientId}/{request.ToolId}", safe)
            : safe;
    }

    private McpGatewayDecision Reject(McpGatewayRequest req, string stage, string code, string reason)
    {
        _inspector.Record(req.CorrelationId, req.SessionId, req.ClientId, req.ToolId, false, 0, $"[{stage}/{code}] {reason}");
        return new McpGatewayDecision(false, stage, code, reason);
    }

    private static bool IsValidJsonObject(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return true;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch { return false; }
    }
}

public static class NoxPluginValidator
{
    public static NoxPluginValidationResult Validate(NoxPluginManifest manifest)
    {
        List<string> findings = [];
        bool blocked = false;
        if (string.IsNullOrWhiteSpace(manifest.PluginId) || string.IsNullOrWhiteSpace(manifest.Name))
        {
            findings.Add("PluginId oder Name fehlt.");
            blocked = true;
        }
        if (!Enum.IsDefined(manifest.Kind) || !Version.TryParse(manifest.Version, out _) ||
            !Version.TryParse(manifest.MinNoxVersion, out var minimum) || minimum > Version.Parse(NoxConstants.AppVersion.Split('-')[0]))
        {
            findings.Add("Unbekannter Plugin-Typ oder inkompatible Version.");
            blocked = true;
        }
        if (!Enum.IsDefined(manifest.RequestedPermission) || manifest.RequestedPermission >= PermissionLevel.Level4CriticalAdmin)
        {
            findings.Add($"Unzulässige Rechteanforderung: {manifest.RequestedPermission}.");
            blocked = true;
        }
        bool isolate = !manifest.IsTrustedFirstParty && manifest.Kind is NoxPluginKind.NativePlugin or NoxPluginKind.AppExtension;
        if (isolate)
        {
            findings.Add("Nicht-First-Party ausführbarer Plugin-Code wird nicht im Nox-Hauptprozess geladen (Prozessisolation erforderlich).");
            if (string.IsNullOrWhiteSpace(manifest.Sha256Integrity))
                findings.Add("Hinweis: Keine SHA-256-Integritätsprüfsumme angegeben.");
        }
        return new NoxPluginValidationResult(!blocked, isolate, findings);
    }
}
