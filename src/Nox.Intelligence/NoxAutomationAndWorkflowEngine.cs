using Nox.Contracts;
using Nox.Contracts.Agents;

namespace Nox.Intelligence;

/// <summary>
/// V6.2 Automatisierungs- &amp; Workflow-Engine mit Idempotenz-Schutz gegen Doppelausführung.
/// Keine unbegrenzte Hintergrundüberwachung und keine kritischen Systemaktionen ohne Freigabe!
/// </summary>
public sealed class NoxAutomationEngine
{
    private readonly List<NoxAutomationRule> _rules = [];
    private readonly HashSet<string> _executedIdempotencyKeys = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<NoxAutomationRule> GetRules() => _rules.ToList();

    public void SeedDefaultSafeRules()
    {
        if (_rules.Count > 0) return;
        _rules.Add(new("auto.gaming", "Gaming-Modus bei erkanntem Spiel vorschlagen", "Event", "ProcessDetected:Roblox", "gaming:prompt", null, true, PermissionLevel.Level1SafeLocal));
        _rules.Add(new("auto.backup_reminder", "Wöchentliche Backup-Erinnerung (Freitag)", "Schedule", "Weekly:Fri 18:00", "reminder:backup", "nox", true, PermissionLevel.Level1SafeLocal));
        _rules.Add(new("auto.build_check", "Projektstatus-Prüfung (manuell auslösbar)", "Manual", "OnDemand", "workflow:dev-check", "nox", false, PermissionLevel.Level0ReadInfo));
    }

    public bool SetEnabled(string ruleId, bool enabled)
    {
        int idx = _rules.FindIndex(r => string.Equals(r.RuleId, ruleId, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) return false;
        _rules[idx] = _rules[idx] with { Enabled = enabled };
        return true;
    }

    public bool TryExecuteRule(string ruleId, string idempotencyKey, PermissionLevel ceiling, Func<NoxAutomationRule, string> executor, out string resultMessage)
    {
        int idx = _rules.FindIndex(r => string.Equals(r.RuleId, ruleId, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) { resultMessage = "Automationsregel nicht gefunden."; return false; }
        NoxAutomationRule rule = _rules[idx];
        if (!rule.Enabled) { resultMessage = "Automationsregel ist deaktiviert."; return false; }
        if (rule.RequiredPermission >= PermissionLevel.Level4CriticalAdmin || rule.RequiredPermission > ceiling)
        {
            resultMessage = $"Blockiert: Berechtigung {rule.RequiredPermission} nicht freigegeben.";
            return false;
        }
        if (!_executedIdempotencyKeys.Add($"{ruleId}:{idempotencyKey}"))
        {
            resultMessage = "Übersprungen (Idempotenz-Schutz gegen Doppelausführung).";
            return false;
        }

        try
        {
            string msg = executor(rule);
            _rules[idx] = rule with { LastExecutedUtc = DateTimeOffset.UtcNow, LastResult = msg };
            resultMessage = msg;
            return true;
        }
        catch (Exception ex)
        {
            _rules[idx] = rule with { LastExecutedUtc = DateTimeOffset.UtcNow, LastResult = $"Fehler: {ex.Message}" };
            resultMessage = ex.Message;
            return false;
        }
    }
}

public static class NoxWorkflowCatalog
{
    public static IReadOnlyList<NoxWorkflowDefinition> DefaultTemplates { get; } =
    [
        new("workflow.dev-check", "Entwicklungs-Check (Read-Only)", "Prüft Projektstruktur, Logs & Diagnose ohne automatische Dateiänderungen.",
        [
            new("w1", "Projektstruktur prüfen", "analyze_project_folder", "{}", RequiresConfirmation: false),
            new("w2", "Nox Eigendiagnose", "diagnose_nox", "{}", RequiresConfirmation: false),
            new("w3", "Fehlerprotokolle auswerten", "read_error_logs", "{}", RequiresConfirmation: false)
        ], RequiresFinalApproval: false),

        new("workflow.security-audit", "Autorisiertes Sicherheits-Audit", "Prüft Systemstatus, Berechtigungen & Logs auf Hinweise.",
        [
            new("s1", "Systemstatus erfassen", "get_system_status", "{}", RequiresConfirmation: false),
            new("s2", "Prozesse sichten", "get_running_processes", "{}", RequiresConfirmation: false),
            new("s3", "Fehlerlogs prüfen", "read_error_logs", "{}", RequiresConfirmation: false)
        ], RequiresFinalApproval: true)
    ];
}
