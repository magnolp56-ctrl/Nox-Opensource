namespace Nox.Contracts.Agents;

/// <summary>
/// Vorbereitende, versionierte Schnittstellen für Nox V6.2 (Agents, Skills, MCP &amp; Workflows).
/// Noch keine autonome Ausführung — sämtliche künftigen Agenten müssen dieselbe unabhängige
/// PermissionBroker-/Sicherheitsarchitektur nutzen.
/// </summary>
public enum NoxAgentKind
{
    Coding = 0,
    Research = 1,
    Security = 2,
    Business = 3,
    Productivity = 4,
    Supervisor = 5
}

public sealed record AgentTaskRequest(
    string TaskId,
    NoxAgentKind TargetAgent,
    string Goal,
    string? ProjectId,
    IReadOnlyList<string> AuthorizedPaths,
    PermissionLevel MaxAllowedLevel,
    bool RequiresUserApprovalForChanges = true);

public sealed record AgentTaskResult(
    string TaskId,
    bool Succeeded,
    string Summary,
    IReadOnlyList<string> ExecutedToolIds,
    IReadOnlyList<string> PendingApprovals,
    string? ErrorMessage = null);

public interface INoxAgent
{
    string AgentId { get; }
    string DisplayName { get; }
    NoxAgentKind Kind { get; }
    string ContractVersion { get; }
    PermissionLevel RequiredBaselinePermission { get; }
    Task<AgentTaskResult> ExecuteAsync(AgentTaskRequest request, CancellationToken cancellationToken = default);
}

public interface INoxSkill
{
    string SkillId { get; }
    string DisplayName { get; }
    string Description { get; }
    PermissionLevel PermissionLevel { get; }
    Task<string> InvokeAsync(string jsonInput, CancellationToken cancellationToken = default);
}

public interface INoxMcpClient
{
    string ServerId { get; }
    string DisplayName { get; }
    bool IsConnected { get; }
    Task<IReadOnlyList<string>> ListToolsAsync(CancellationToken cancellationToken = default);
    Task<string> CallToolAsync(string toolName, string jsonArgs, CancellationToken cancellationToken = default);
}

public sealed record NoxWorkflowStep(
    string StepId,
    string Title,
    string SkillOrToolId,
    string JsonParameters,
    bool RequiresConfirmation = true);
