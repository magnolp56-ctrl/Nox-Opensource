using System.Collections.Concurrent;
using Nox.Contracts;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Security;

namespace Nox.Intelligence;

/// <summary>
/// Deterministische Registry für Nox-KI-Werkzeuge. Jede Ausführung läuft über den IPermissionBroker.
/// </summary>
public sealed class NoxToolRegistry
{
    private readonly ConcurrentDictionary<string, INoxTool> _tools = new(StringComparer.OrdinalIgnoreCase);
    private readonly IPermissionBroker _permissionBroker;

    public NoxToolRegistry(IPermissionBroker permissionBroker)
    {
        _permissionBroker = permissionBroker ?? throw new ArgumentNullException(nameof(permissionBroker));
    }

    public void Register(INoxTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        _tools[tool.Definition.Name] = tool;
    }

    public IReadOnlyList<AiToolDefinition> GetDefinitions() =>
        _tools.Values.Select(t => t.Definition).OrderBy(t => t.Name).ToList();

    public async Task<AiToolResult> ExecuteAsync(
        AiToolCall call,
        PermissionLevel grantedCeiling,
        bool userConfirmed = false,
        bool isUntrustedOrigin = false,
        CancellationToken cancellationToken = default)
    {
        if (!_tools.TryGetValue(call.Name, out INoxTool? tool))
        {
            return new AiToolResult(call.CallId, call.Name, false, $"Unbekanntes Werkzeug: {call.Name}", PermissionLevel.Level0ReadInfo, "TOOL_NOT_FOUND");
        }

        PermissionDecision decision = _permissionBroker.Evaluate(
            new PermissionRequest(
                ActionId: $"tool:{tool.Definition.Name}",
                Description: tool.Definition.Description,
                RequiredLevel: tool.Definition.RequiredPermission,
                Initiator: "Nox.Intelligence",
                TargetResource: call.ArgumentsJson,
                IsUntrustedOrigin: isUntrustedOrigin),
            grantedCeiling,
            userConfirmed);

        if (!decision.IsAllowed)
        {
            return new AiToolResult(
                call.CallId,
                call.Name,
                Succeeded: false,
                Output: decision.Reason,
                PermissionUsed: tool.Definition.RequiredPermission,
                ErrorCode: decision.RequiresUserConfirmation ? "CONFIRMATION_REQUIRED" : "PERMISSION_DENIED");
        }

        return await tool.ExecuteAsync(call, userConfirmed, cancellationToken).ConfigureAwait(false);
    }
}
