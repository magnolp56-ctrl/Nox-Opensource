namespace Nox.Contracts.Agents;

public enum MasterTaskPhase
{
    Understand = 0,
    Context = 1,
    Analyze = 2,
    Plan = 3,
    Authorize = 4,
    Execute = 5,
    Verify = 6,
    Fix = 7,
    Review = 8,
    Deliver = 9
}

public enum NoxAgentSpecialization
{
    GeneralIntelligence = 0,
    AdvancedCoding = 1,
    Research = 2,
    Security = 3,
    Business = 4,
    Data = 5,
    Creative = 6,
    DevOps = 7,
    Productivity = 8,
    QualityAssurance = 9,
    SystemEngineer = 10,
    Architect = 11
}

public enum NoxAgentRunState
{
    Pending = 0,
    Running = 1,
    Paused = 2,
    WaitingApproval = 3,
    Completed = 4,
    Failed = 5,
    Cancelled = 6
}

public enum NoxToolOrigin
{
    NativeNox = 0,
    WindowsIntegration = 1,
    Mcp = 2,
    Provider = 3,
    Local = 4,
    Project = 5,
    UserDefined = 6
}

public enum NoxRiskClass
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public enum NoxResearchMode
{
    Quick = 0,
    Standard = 1,
    Advanced = 2,
    Deep = 3
}

public enum NoxApprovalScope
{
    Once = 0,
    Session = 1,
    TaskScope = 2
}

public enum NoxApprovalDecision
{
    Pending = 0,
    Approved = 1,
    Denied = 2,
    Revoked = 3
}

public sealed record NoxAgentProfile(
    string AgentId,
    string DisplayName,
    NoxAgentSpecialization Specialization,
    string Description,
    string SystemFocus,
    PermissionLevel MaxDefaultPermission,
    IReadOnlyList<string> PreferredSkills,
    IReadOnlyList<string> AllowedToolIds,
    bool AllowsParallelSubtasks = false);

public sealed record NoxTaskStepRecord(
    string StepId,
    MasterTaskPhase Phase,
    string Title,
    string? ToolId,
    bool RequiresConfirmation,
    bool IsCompleted,
    bool IsReversible,
    string? OutputSummary = null,
    string? ErrorMessage = null);

public sealed record NoxSupervisorLimits(
    int MaxRuntimeSeconds = 180,
    int MaxToolCalls = 12,
    int MaxRetries = 2,
    int MaxConcurrency = 2,
    int MaxTokens = 16_000,
    double MaxCostUsd = 0.25);

public sealed record NoxAgentTaskState(
    string TaskId,
    string? ProjectId,
    string Goal,
    string ActiveAgentId,
    string ModelUsed,
    MasterTaskPhase CurrentPhase,
    NoxAgentRunState RunState,
    IReadOnlyList<NoxTaskStepRecord> Steps,
    int ToolCallsUsed,
    int TokensUsed,
    double CostUsedUsd,
    string SummaryReport,
    string? LastError,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record NoxSkillManifest(
    string SkillId,
    string Name,
    string Description,
    string Version,
    string Author,
    string Category,
    IReadOnlyList<string> Dependencies,
    PermissionLevel MaxPermissionHint,
    bool ContainsExecutableCode,
    string InstructionsMarkdown,
    string? SourcePath = null,
    bool IsEnabled = true);

public sealed record NoxSkillSecurityReport(
    string SkillId,
    bool IsSafeToEnable,
    bool RequiresManualCodeApproval,
    IReadOnlyList<string> Findings);

public sealed record NoxMcpServerConfig(
    string ServerId,
    string DisplayName,
    string Transport,
    string CommandOrUrl,
    string Arguments,
    bool Enabled,
    bool IsLocalStdio,
    PermissionLevel MaxPermissionCeiling,
    int TimeoutSeconds = 15);

public sealed record NoxMcpToolInfo(
    string ServerId,
    string ToolName,
    string Description,
    string InputSchemaJson);

public sealed record NoxMcpResourceInfo(
    string ServerId,
    string Uri,
    string Name,
    string? MimeType);

public sealed record NoxToolMetadata(
    string ToolId,
    string Version,
    string Description,
    NoxToolOrigin Origin,
    NoxRiskClass RiskClass,
    PermissionLevel RequiredPermission,
    int TimeoutSeconds = 20,
    int MaxCallsPerTask = 6,
    bool IsReversible = true);

public sealed record NoxApprovalRequest(
    string RequestId,
    string TaskId,
    string AgentId,
    string ToolId,
    string ActionSummary,
    string TargetResource,
    string DataTransferNote,
    double EstimatedCostUsd,
    NoxRiskClass RiskClass,
    bool IsReversible,
    NoxApprovalDecision Decision,
    NoxApprovalScope? GrantedScope,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? DecidedAtUtc = null);

public sealed record NoxAutomationRule(
    string RuleId,
    string Name,
    string TriggerType,
    string ScheduleOrEvent,
    string ActionId,
    string? ProjectId,
    bool Enabled,
    PermissionLevel RequiredPermission,
    DateTimeOffset? LastExecutedUtc = null,
    string? LastResult = null);

public sealed record NoxWorkflowDefinition(
    string WorkflowId,
    string Name,
    string Description,
    IReadOnlyList<NoxWorkflowStep> Steps,
    bool RequiresFinalApproval = true);

public sealed record NoxKnowledgeEntry(
    string Id,
    string? ProjectId,
    string Title,
    string Content,
    string SourceLabel,
    int Version,
    bool IsTrustedUserProvided,
    DateTimeOffset UpdatedAtUtc);

public sealed record NoxLearningObservation(
    string Id,
    string Category, // Experience | Preference | WorkflowTip | SkillSuggestion (KEIN Modelltraining!)
    string Summary,
    string? ProjectId,
    bool UserConfirmed,
    DateTimeOffset CreatedAtUtc);

// =========================================================================
// V7.0 Vorbereitung — Controlled Self-Improvement (rein analysierend!)
// Keine automatische Selbstmodifikation, keine Änderung eigener Sicherheitsgrenzen.
// =========================================================================

public sealed record NoxEvolutionProposal(
    string ProposalId,
    string TargetArea,
    string Rationale,
    string ProposedChangeSummary,
    string IsolatedBranchHint,
    bool ModifiesSecurityBoundaries,
    bool RequiresUserApproval = true);

public interface INoxEvolutionAnalyzer
{
    string AnalyzerId { get; }
    Task<IReadOnlyList<NoxEvolutionProposal>> AnalyzeReadOnlyAsync(string authorizedRepoPath, CancellationToken cancellationToken = default);
}
