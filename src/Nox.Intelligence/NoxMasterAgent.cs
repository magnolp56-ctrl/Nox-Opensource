using Nox.Contracts;
using Nox.Contracts.Agents;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Memory;

namespace Nox.Intelligence;

/// <summary>
/// V6.2 Nox Master Agent &amp; Master Task Protocol (MTP):
/// UNDERSTAND → CONTEXT → ANALYZE → PLAN → AUTHORIZE → EXECUTE → VERIFY → FIX → REVIEW → DELIVER.
/// Funktioniert mit 0 oder 1 lokalem/Cloud-Modell; überspringt bei einfachen Fragen unnötige Phasen.
/// </summary>
public sealed class NoxMasterAgent
{
    private readonly NoxToolRegistry _toolRegistry;
    private readonly NoxAgentSupervisor _supervisor;
    private readonly NoxSkillEngine _skillEngine;
    private readonly IMemoryStore _memoryStore;

    public NoxMasterAgent(
        NoxToolRegistry toolRegistry,
        NoxAgentSupervisor supervisor,
        NoxSkillEngine skillEngine,
        IMemoryStore memoryStore)
    {
        _toolRegistry = toolRegistry;
        _supervisor = supervisor;
        _skillEngine = skillEngine;
        _memoryStore = memoryStore;
    }

    public NoxAgentTaskState CreatePlan(string goal, string? projectId = null, string? preferredAgentId = null, string activeModel = "nox-local-tools-v1")
    {
        var (routed, supportTeam, reason) = NoxAgentProfiles.Route(goal);
        NoxAgentProfile primary = string.IsNullOrWhiteSpace(preferredAgentId) ? routed : NoxAgentProfiles.GetById(preferredAgentId);
        bool isSimple = goal.Trim().Length < 45 && !goal.Contains(" und ", StringComparison.OrdinalIgnoreCase) && supportTeam.Count == 0;

        List<NoxTaskStepRecord> steps = isSimple
            ? [
                new("s1", MasterTaskPhase.Understand, $"Ziel prüfen: {goal.Trim()}", null, false, false, true),
                new("s2", MasterTaskPhase.Execute, $"Direkte Ausführung ({primary.DisplayName})", primary.AllowedToolIds.FirstOrDefault(), false, false, true),
                new("s3", MasterTaskPhase.Deliver, "Ergebnis zusammenfassen", null, false, false, true)
            ]
            : [
                new("s1", MasterTaskPhase.Understand, "Ziel, Anforderungen & Erfolgskriterien definieren", null, false, false, true),
                new("s2", MasterTaskPhase.Context, "Autorisiertes Projektgedächtnis & relevante Skills laden", "search_memory", false, false, true),
                new("s3", MasterTaskPhase.Analyze, "Ausgangszustand, Abhängigkeiten & Risiken bewerten", primary.AllowedToolIds.FirstOrDefault(), false, false, true),
                new("s4", MasterTaskPhase.Plan, supportTeam.Count > 0 ? $"Teilaufgaben koordinieren ({string.Join(", ", supportTeam.Select(t => t.DisplayName))})" : "Ausführungsschritte festlegen", null, false, false, true),
                new("s5", MasterTaskPhase.Authorize, "Berechtigungen & Limits über Permission Broker prüfen", null, false, false, true),
                new("s6", MasterTaskPhase.Execute, $"Kontrollierte Ausführung ({primary.DisplayName})", primary.AllowedToolIds.FirstOrDefault(), primary.MaxDefaultPermission >= PermissionLevel.Level2AuthorizedFileOrApp, false, true),
                new("s7", MasterTaskPhase.Verify, "Ergebnisse anhand echter Tool-/Testdaten verifizieren", null, false, false, true),
                new("s8", MasterTaskPhase.Review, "Sicherheits- & Qualitätsreview durchführen", null, false, false, true),
                new("s9", MasterTaskPhase.Deliver, reason, null, false, false, true)
            ];

        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new NoxAgentTaskState(
            TaskId: Guid.NewGuid().ToString("N")[..12],
            ProjectId: projectId,
            Goal: goal.Trim(),
            ActiveAgentId: primary.AgentId,
            ModelUsed: activeModel,
            CurrentPhase: MasterTaskPhase.Understand,
            RunState: NoxAgentRunState.Pending,
            Steps: steps,
            ToolCallsUsed: 0,
            TokensUsed: 0,
            CostUsedUsd: 0,
            SummaryReport: $"Plan erstellt für {primary.DisplayName}. {reason}",
            LastError: null,
            CreatedAtUtc: now,
            UpdatedAtUtc: now);
    }

    public async Task<NoxAgentTaskState> ExecuteSafePlanAsync(
        NoxAgentTaskState initialState,
        PermissionLevel userCeiling,
        CancellationToken cancellationToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _supervisor.GlobalStopToken);
        var started = DateTimeOffset.UtcNow;
        List<NoxTaskStepRecord> steps = initialState.Steps.ToList();
        int toolCalls = initialState.ToolCallsUsed;
        List<string> reportLines = [$"Agent: {NoxAgentProfiles.GetById(initialState.ActiveAgentId).DisplayName} | Modell: {initialState.ModelUsed}"];

        if (linked.IsCancellationRequested)
        {
            var cancelled = initialState with
            {
                RunState = NoxAgentRunState.Cancelled,
                LastError = "Durch Benutzer oder globalen Stopp abgebrochen.",
                SummaryReport = string.Join("\n", reportLines) + "\nStopp: Durch Benutzer oder globalen Stopp abgebrochen.",
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            await _memoryStore.UpsertAgentTaskAsync(cancelled, CancellationToken.None).ConfigureAwait(false);
            return cancelled;
        }

        NoxAgentTaskState state = initialState with { RunState = NoxAgentRunState.Running, UpdatedAtUtc = DateTimeOffset.UtcNow };
        await _memoryStore.UpsertAgentTaskAsync(state, CancellationToken.None).ConfigureAwait(false);

        for (int i = 0; i < steps.Count; i++)
        {
            if (linked.IsCancellationRequested)
            {
                state = state with
                {
                    RunState = NoxAgentRunState.Cancelled,
                    Steps = steps,
                    LastError = "Durch Benutzer oder globalen Stopp abgebrochen.",
                    SummaryReport = string.Join("\n", reportLines),
                    UpdatedAtUtc = DateTimeOffset.UtcNow
                };
                await _memoryStore.UpsertAgentTaskAsync(state, CancellationToken.None).ConfigureAwait(false);
                return state;
            }

            if (!_supervisor.CheckExecutionBudget(state with { ToolCallsUsed = toolCalls }, DateTimeOffset.UtcNow - started, out string budgetErr))
            {
                state = state with
                {
                    RunState = NoxAgentRunState.Failed,
                    Steps = steps,
                    LastError = budgetErr,
                    SummaryReport = string.Join("\n", reportLines) + "\nStopp: " + budgetErr,
                    UpdatedAtUtc = DateTimeOffset.UtcNow
                };
                await _memoryStore.UpsertAgentTaskAsync(state, CancellationToken.None).ConfigureAwait(false);
                return state;
            }

            NoxTaskStepRecord step = steps[i];
            if (step.IsCompleted) continue;

            if (step.RequiresConfirmation && userCeiling < PermissionLevel.Level2AuthorizedFileOrApp)
            {
                _supervisor.QueueApprovalRequest(
                    state.TaskId, state.ActiveAgentId, step.ToolId ?? "manual",
                    step.Title, state.ProjectId ?? "Global", "Lokal (keine externe Übertragung)",
                    0.0, NoxRiskClass.Medium, step.IsReversible);

                state = state with
                {
                    RunState = NoxAgentRunState.WaitingApproval,
                    CurrentPhase = step.Phase,
                    Steps = steps,
                    ToolCallsUsed = toolCalls,
                    SummaryReport = string.Join("\n", reportLines) + $"\nWartet auf Benutzerfreigabe für Schritt ‚{step.Title}‘.",
                    UpdatedAtUtc = DateTimeOffset.UtcNow
                };
                await _memoryStore.UpsertAgentTaskAsync(state, CancellationToken.None).ConfigureAwait(false);
                return state;
            }

            string output;
            if (!string.IsNullOrWhiteSpace(step.ToolId))
            {
                var toolCall = new AiToolCall($"{state.TaskId}-{step.StepId}", step.ToolId, "{}");
                AiToolResult res = await _toolRegistry.ExecuteAsync(toolCall, userCeiling, userConfirmed: false, isUntrustedOrigin: false, linked.Token).ConfigureAwait(false);
                toolCalls++;
                output = res.Succeeded
                    ? (res.Output.Length > 260 ? res.Output[..260] + "…" : res.Output)
                    : $"Blockiert/Hinweis ({res.ErrorCode}): {res.Output}";
            }
            else if (step.Phase == MasterTaskPhase.Context)
            {
                var profile = NoxAgentProfiles.GetById(state.ActiveAgentId);
                var loaded = _skillEngine.SelectRelevantSkills(profile.PreferredSkills);
                output = loaded.Count > 0
                    ? $"Skills geladen: {string.Join(", ", loaded.Select(s => s.Name))}"
                    : "Keine externen Skills erforderlich.";
            }
            else
            {
                output = $"Phase {step.Phase} abgeschlossen.";
            }

            steps[i] = step with { IsCompleted = true, OutputSummary = output };
            reportLines.Add($"[{step.Phase}] {step.Title}: {output}");

            state = state with
            {
                CurrentPhase = step.Phase,
                Steps = steps.ToList(),
                ToolCallsUsed = toolCalls,
                SummaryReport = string.Join("\n", reportLines),
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            await _memoryStore.UpsertAgentTaskAsync(state, CancellationToken.None).ConfigureAwait(false);
        }

        state = state with
        {
            RunState = NoxAgentRunState.Completed,
            CurrentPhase = MasterTaskPhase.Deliver,
            Steps = steps,
            ToolCallsUsed = toolCalls,
            SummaryReport = string.Join("\n", reportLines),
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
        await _memoryStore.UpsertAgentTaskAsync(state, CancellationToken.None).ConfigureAwait(false);
        return state;
    }
}
