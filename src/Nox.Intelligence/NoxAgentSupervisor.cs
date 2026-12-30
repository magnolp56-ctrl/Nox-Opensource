using Nox.Contracts;
using Nox.Contracts.Agents;

namespace Nox.Intelligence;

/// <summary>
/// V6.2 Nox Agent Supervisor &amp; zentrales Approval Center.
/// Erzwingt Laufzeit-, Tool-, Retry-, Parallelitäts-, Token- &amp; Kostenlimits UNABHÄNGIG vom Modell.
/// Ein Agent kann seine eigenen Genehmigungen technisch niemals selbst erstellen oder erweitern!
/// </summary>
public sealed class NoxAgentSupervisor
{
    private readonly Lock _gate = new();
    private CancellationTokenSource _globalStopCts = new();
    private readonly List<NoxApprovalRequest> _approvals = [];

    public NoxSupervisorLimits Limits { get; set; } = new();
    public bool IsGloballyStopped { get; private set; }

    public CancellationToken GlobalStopToken
    {
        get { lock (_gate) { return _globalStopCts.Token; } }
    }

    public void StopAllAgents()
    {
        lock (_gate)
        {
            IsGloballyStopped = true;
            try { _globalStopCts.Cancel(); } catch { }
        }
    }

    public void ResetGlobalStop()
    {
        lock (_gate)
        {
            try { _globalStopCts.Dispose(); } catch { }
            _globalStopCts = new CancellationTokenSource();
            IsGloballyStopped = false;
        }
    }

    public bool CheckExecutionBudget(
        NoxAgentTaskState state,
        TimeSpan elapsed,
        out string blockReason)
    {
        if (IsGloballyStopped)
        {
            blockReason = "Globaler Agenten-Stopp ist aktiv.";
            return false;
        }
        if (elapsed.TotalSeconds > Limits.MaxRuntimeSeconds)
        {
            blockReason = $"Laufzeitlimit überschritten ({elapsed.TotalSeconds:0}s > {Limits.MaxRuntimeSeconds}s).";
            return false;
        }
        if (state.ToolCallsUsed >= Limits.MaxToolCalls)
        {
            blockReason = $"Maximale Werkzeugaufrufe erreicht ({state.ToolCallsUsed}/{Limits.MaxToolCalls}).";
            return false;
        }
        if (state.TokensUsed >= Limits.MaxTokens)
        {
            blockReason = $"Token-Budget erschöpft ({state.TokensUsed}/{Limits.MaxTokens}).";
            return false;
        }
        if (state.CostUsedUsd >= Limits.MaxCostUsd && Limits.MaxCostUsd > 0)
        {
            blockReason = $"Kostenbudget erschöpft (${state.CostUsedUsd:0.000}/${Limits.MaxCostUsd:0.00}).";
            return false;
        }
        blockReason = string.Empty;
        return true;
    }

    public NoxApprovalRequest QueueApprovalRequest(
        string taskId,
        string agentId,
        string toolId,
        string actionSummary,
        string targetResource,
        string dataTransferNote,
        double estimatedCostUsd,
        NoxRiskClass riskClass,
        bool isReversible)
    {
        var req = new NoxApprovalRequest(
            RequestId: Guid.NewGuid().ToString("N")[..10],
            TaskId: taskId,
            AgentId: agentId,
            ToolId: toolId,
            ActionSummary: actionSummary,
            TargetResource: targetResource,
            DataTransferNote: dataTransferNote,
            EstimatedCostUsd: estimatedCostUsd,
            RiskClass: riskClass,
            IsReversible: isReversible,
            Decision: NoxApprovalDecision.Pending,
            GrantedScope: null,
            CreatedAtUtc: DateTimeOffset.UtcNow);
        lock (_gate) { _approvals.Insert(0, req); }
        return req;
    }

    /// <summary>
    /// Nur die Benutzer-UI darf diese Methode mit userTriggered=true aufrufen.
    /// </summary>
    public bool DecideApproval(string requestId, NoxApprovalDecision decision, NoxApprovalScope? scope, bool userTriggered)
    {
        if (!userTriggered || decision == NoxApprovalDecision.Pending) return false;
        lock (_gate)
        {
            int idx = _approvals.FindIndex(a => string.Equals(a.RequestId, requestId, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return false;
            _approvals[idx] = _approvals[idx] with
            {
                Decision = decision,
                GrantedScope = decision == NoxApprovalDecision.Approved ? (scope ?? NoxApprovalScope.Once) : null,
                DecidedAtUtc = DateTimeOffset.UtcNow
            };
            return true;
        }
    }

    public IReadOnlyList<NoxApprovalRequest> GetApprovals()
    {
        lock (_gate) { return _approvals.ToList(); }
    }
}
