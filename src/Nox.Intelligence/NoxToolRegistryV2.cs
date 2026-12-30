using System.Collections.Concurrent;
using Nox.Contracts;
using Nox.Contracts.Agents;
using Nox.Contracts.Intelligence;

namespace Nox.Intelligence;

/// <summary>
/// V6.2 Tool Registry 2.0 — ergänzt die bestehende NoxToolRegistry um Herkunft, Risikoklasse,
/// Version, Timeouts &amp; Call-Count-Limits pro Aufgabe gegen Endlos-Schleifen.
/// </summary>
public sealed class NoxToolMetadataCatalog
{
    private readonly ConcurrentDictionary<string, NoxToolMetadata> _meta = new(StringComparer.OrdinalIgnoreCase);

    public void RegisterDefaultMetadataForBuiltInTools()
    {
        Register(new("get_current_time", "1.0.0", "Liest lokale Zeit & Zeitzone.", NoxToolOrigin.NativeNox, NoxRiskClass.Low, PermissionLevel.Level0ReadInfo, 5, 10, true));
        Register(new("get_system_status", "1.0.0", "Liest CPU-, RAM-, GPU-, Akku- & Speicherwerte.", NoxToolOrigin.WindowsIntegration, NoxRiskClass.Low, PermissionLevel.Level0ReadInfo, 10, 8, true));
        Register(new("get_running_processes", "1.0.0", "Liest laufende Prozesse (schreibgeschützt).", NoxToolOrigin.WindowsIntegration, NoxRiskClass.Low, PermissionLevel.Level0ReadInfo, 10, 6, true));
        Register(new("analyze_resources", "1.0.0", "Analysiert Engpässe & Top-Verbraucher.", NoxToolOrigin.NativeNox, NoxRiskClass.Low, PermissionLevel.Level0ReadInfo, 10, 6, true));
        Register(new("search_installed_apps", "1.0.0", "Durchsucht installierte Programme.", NoxToolOrigin.WindowsIntegration, NoxRiskClass.Low, PermissionLevel.Level0ReadInfo, 10, 6, true));
        Register(new("launch_app", "1.0.0", "Startet autorisierte Anwendungen.", NoxToolOrigin.WindowsIntegration, NoxRiskClass.Medium, PermissionLevel.Level2AuthorizedFileOrApp, 10, 3, true));
        Register(new("search_memory", "1.0.0", "Durchsucht lokales SQLite-Gedächtnis.", NoxToolOrigin.NativeNox, NoxRiskClass.Low, PermissionLevel.Level0ReadInfo, 5, 8, true));
        Register(new("search_authorized_files", "1.0.0", "Durchsucht ausschließlich freigegebene Ordner.", NoxToolOrigin.Project, NoxRiskClass.Low, PermissionLevel.Level2AuthorizedFileOrApp, 15, 6, true));
        Register(new("analyze_project_folder", "1.0.0", "Analysiert Struktur eines autorisierten Projektordners.", NoxToolOrigin.Project, NoxRiskClass.Low, PermissionLevel.Level2AuthorizedFileOrApp, 15, 4, true));
        Register(new("open_windows_settings", "1.0.0", "Öffnet offizielle ms-settings:-Seiten.", NoxToolOrigin.WindowsIntegration, NoxRiskClass.Low, PermissionLevel.Level1SafeLocal, 5, 3, true));
        Register(new("read_error_logs", "1.0.0", "Liest bereinigte Nox-Fehlerprotokolle.", NoxToolOrigin.NativeNox, NoxRiskClass.Low, PermissionLevel.Level0ReadInfo, 8, 5, true));
        Register(new("diagnose_nox", "1.0.0", "Führt Nox-Eigendiagnose aus.", NoxToolOrigin.NativeNox, NoxRiskClass.Low, PermissionLevel.Level0ReadInfo, 8, 5, true));
    }

    public void Register(NoxToolMetadata metadata) => _meta[metadata.ToolId] = metadata;

    public NoxToolMetadata? Get(string toolId) => _meta.TryGetValue(toolId, out NoxToolMetadata? m) ? m : null;

    public IReadOnlyList<NoxToolMetadata> GetAll() => _meta.Values.OrderBy(m => m.Origin).ThenBy(m => m.ToolId).ToList();

    public static bool ValidateCallCount(NoxToolMetadata meta, int alreadyCalledForTask, out string reason)
    {
        if (alreadyCalledForTask >= meta.MaxCallsPerTask)
        {
            reason = $"Werkzeuglimit für ‚{meta.ToolId}‘ erreicht ({alreadyCalledForTask}/{meta.MaxCallsPerTask}) — Rekursionsschutz aktiv.";
            return false;
        }
        reason = string.Empty;
        return true;
    }
}
