namespace Nox.Contracts.Platform;

// =========================================================================
// V7.0 MCP Core, Plugin Engine, Evolution Engine, Update & V8.0 Readiness
// =========================================================================

public enum McpTrustLevel
{
    Blocked = 0,
    Unverified = 1,
    Restricted = 2,
    UserApproved = 3,
    NativeTrusted = 4
}

[Flags]
public enum McpToolFlags
{
    None = 0,
    ReadOnly = 1,
    Reversible = 2,
    Idempotent = 4,
    External = 8,
    Sensitive = 16,
    Administrative = 32,
    Destructive = 64
}

public sealed record McpToolContract(
    string ToolId,
    string Namespace,
    string Version,
    string Description,
    string InputSchemaJson,
    string OutputSchemaJson,
    PermissionLevel RequiredPermission,
    McpToolFlags Flags,
    int TimeoutSeconds = 15,
    bool IsNative = true);

public sealed record McpGatewayRequest(
    string CorrelationId,
    string SessionId,
    string ClientId,
    McpTrustLevel TrustLevel,
    string ToolId,
    string ArgumentsJson,
    string? ProjectId,
    PermissionLevel GrantedCeiling,
    bool UserConfirmed,
    bool SessionValid = true);

public sealed record McpGatewayDecision(
    bool Allowed,
    string StageReached,
    string ErrorCode,
    string Reason,
    McpToolContract? Contract = null);

public sealed record McpInspectorEvent(
    string CorrelationId,
    string SessionId,
    string ServerOrClientId,
    string MethodOrTool,
    bool Allowed,
    long DurationMs,
    string RedactedSummary,
    DateTimeOffset TimestampUtc);

public enum NoxPluginKind
{
    Skill = 0,
    McpIntegration = 1,
    NativePlugin = 2,
    ProviderAdapter = 3,
    Widget = 4,
    AppExtension = 5,
    WorkflowTemplate = 6
}

public sealed record NoxPluginManifest(
    string PluginId,
    string Name,
    string Version,
    string Publisher,
    string Description,
    string MinNoxVersion,
    NoxPluginKind Kind,
    IReadOnlyList<string> Dependencies,
    PermissionLevel RequestedPermission,
    string EntryPoint,
    string? Sha256Integrity,
    bool IsTrustedFirstParty = false,
    bool IsEnabled = false);

public sealed record NoxPluginValidationResult(
    bool CanEnable,
    bool RequiresProcessIsolation,
    IReadOnlyList<string> Findings);

public enum NoxAutonomyLevel
{
    Level0Disabled = 0,
    Level1Observe = 1,
    Level2Recommend = 2,
    Level3Prepare = 3,
    Level4Validate = 4,
    Level5ApprovedDeployment = 5
}

public enum NoxProposalPriority
{
    P0Critical = 0,
    P1High = 1,
    P2Medium = 2,
    P3Low = 3,
    P4Experimental = 4
}

public enum NoxEvolutionStage
{
    Observe, Diagnose, Propose, Authorize, Isolate, Implement,
    Build, Test, Evaluate, Review, Approve, Deploy, Monitor, RollbackIfRequired
}

public sealed record NoxDetailedProposal(
    string ProposalId,
    string Title,
    NoxProposalPriority Priority,
    string ProblemDescription,
    IReadOnlyList<string> AffectedComponents,
    string Evidence,
    string ProposedSolution,
    string ExpectedBenefit,
    string Risks,
    string TestStrategy,
    string RollbackStrategy,
    bool TouchesProtectedSecurityBoundary,
    string Status = "Proposed");

public sealed record NoxEvaluationSnapshot(
    string Label,
    int BuildErrors,
    int BuildWarnings,
    int TestsPassed,
    int TestsTotal,
    double WorkingSetMb,
    double IdleCpuPercent,
    int SecurityFindingsCount);

public sealed record NoxEvaluationReport(
    bool PassedAllGates,
    IReadOnlyList<string> GateResults,
    string ComparisonSummary);

public enum NoxReleaseChannel
{
    Stable = 0,
    Preview = 1,
    Developer = 2,
    Experimental = 3
}

public sealed record NoxUpdateCandidate(
    string Version,
    NoxReleaseChannel Channel,
    string ArtifactPath,
    string ExpectedSha256,
    bool HasTrustedAuthenticodeSignature,
    string ChangelogSummary,
    bool UserApproved = false);

public sealed record NoxSecurityFinding(
    string Id,
    string Severity,
    string Component,
    string Evidence,
    string Impact,
    string Remediation,
    string Status);

// =========================================================================
// V8.0 Readiness — Connected Device Ecosystem Interfaces (keine Remote-Steuerung aktiv!)
// =========================================================================

public enum NoxDeviceTrustState
{
    Unpaired = 0,
    PendingPairing = 1,
    PairedRestricted = 2,
    PairedApproved = 3,
    Revoked = 4
}

public sealed record NoxPairedDeviceDescriptor(
    string DeviceId,
    string DisplayName,
    string Platform, // Windows | Android | WearOS
    NoxDeviceTrustState TrustState,
    IReadOnlyList<string> AllowedCapabilities,
    DateTimeOffset? LastSeenUtc);

public interface INoxDeviceSyncChannel
{
    string ChannelId { get; }
    bool IsEncrypted { get; }
    bool IsLocalNetworkOnly { get; }
    Task<IReadOnlyList<NoxPairedDeviceDescriptor>> ListPairedDevicesAsync(CancellationToken cancellationToken = default);
    Task RevokeDeviceAsync(string deviceId, CancellationToken cancellationToken = default);
}
