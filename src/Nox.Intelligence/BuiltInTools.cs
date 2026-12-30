using System.Globalization;
using System.Text.Json;
using Nox.Contracts;
using Nox.Contracts.Events;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Memory;
using Nox.Contracts.Platform;
using Nox.Core;
using Nox.Security;

namespace Nox.Intelligence;

public sealed class GetCurrentTimeTool : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "get_current_time",
        "Liest das aktuelle lokale Datum und die Uhrzeit.",
        PermissionLevel.Level0ReadInfo,
        "{}");

    public Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        DateTime now = DateTime.Now;
        string text = now.ToString("dddd, dd.MM.yyyy — HH:mm:ss", CultureInfo.GetCultureInfo("de-DE"));
        return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, true, text, Definition.RequiredPermission));
    }
}

public sealed class GetSystemStatusTool(IHardwareMonitor monitor) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "get_system_status",
        "Liest echte Hardware-Telemetrie (CPU, RAM, GPU sofern unterstützt, Speicher, Akku, Energieprofil).",
        PermissionLevel.Level0ReadInfo,
        "{}");

    public async Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        SystemTelemetrySnapshot snap = await monitor.CaptureSnapshotAsync(cancellationToken).ConfigureAwait(false);
        double ramUsedGb = snap.Memory.UsedBytes / (1024d * 1024d * 1024d);
        double ramTotalGb = snap.Memory.TotalBytes / (1024d * 1024d * 1024d);
        double noxMb = snap.NoxProcessWorkingSetBytes / (1024d * 1024d);
        string diskInfo = string.Join(", ", snap.Disks.Select(d => $"{d.DriveName} {d.FreeBytes / (1024d * 1024d * 1024d):0.0} GB frei"));
        string batteryInfo = snap.Battery.HasBattery
            ? $"{snap.Battery.ChargePercent}% ({(snap.Battery.IsOnAcPower ? "Netzbetrieb" : "Akku")})"
            : "Kein Akku erkannt";
        string gpuInfo = snap.Gpus.Count > 0
            ? string.Join(", ", snap.Gpus.Select(g => g.UsagePercent.HasValue ? $"{g.Name} ({g.UsagePercent.Value:0.0}%)" : g.Name))
            : "Nicht ermittelt";

        string output = string.Create(CultureInfo.GetCultureInfo("de-DE"),
            $"OS: {snap.OsDescription}\nCPU: {snap.Cpu.UsagePercent:0.0}% ({snap.Cpu.ProcessorName})\nGPU: {gpuInfo}\nRAM: {ramUsedGb:0.00} / {ramTotalGb:0.00} GB ({snap.Memory.UsagePercent:0.0}%)\nSpeicher: {diskInfo}\nAkku: {batteryInfo}\nEnergieprofil: {snap.PowerSchemeName}\nNox-RAM: {noxMb:0.0} MB");
        return new AiToolResult(toolCall.CallId, Definition.Name, true, output, Definition.RequiredPermission);
    }
}

public sealed class SearchInstalledAppsTool(IAppCatalogService appCatalog) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "search_installed_apps",
        "Sucht installierte Windows-Anwendungen anhand eines Suchbegriffs.",
        PermissionLevel.Level0ReadInfo,
        "{\"type\":\"object\",\"properties\":{\"query\":{\"type\":\"string\"}}}");

    public async Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        string query = ReadJsonString(toolCall.ArgumentsJson, "query");
        IReadOnlyList<InstalledAppEntry> apps = await appCatalog.GetInstalledAppsAsync(false, cancellationToken).ConfigureAwait(false);
        List<InstalledAppEntry> matches = string.IsNullOrWhiteSpace(query)
            ? apps.Take(12).ToList()
            : apps.Where(a => a.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)).Take(12).ToList();

        string output = matches.Count == 0
            ? $"Keine Apps für „{query}“ gefunden."
            : string.Join("\n", matches.Select(m => $"- {m.DisplayName} ({m.Source})"));
        return new AiToolResult(toolCall.CallId, Definition.Name, true, output, Definition.RequiredPermission);
    }

    internal static string ReadJsonString(string json, string propertyName)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.TryGetProperty(propertyName, out JsonElement el) && el.ValueKind == JsonValueKind.String)
                return el.GetString() ?? string.Empty;
        }
        catch (JsonException) { }
        return string.Empty;
    }
}

public sealed class LaunchAppTool(IAppCatalogService appCatalog, IProcessLauncher launcher) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "launch_app",
        "Startet eine autorisierte installierte Windows-Anwendung (Level 2).",
        PermissionLevel.Level2AuthorizedFileOrApp,
        "{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"}},\"required\":[\"name\"]}");

    public async Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        string name = SearchInstalledAppsTool.ReadJsonString(toolCall.ArgumentsJson, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return new AiToolResult(toolCall.CallId, Definition.Name, false, "Anwendungsname fehlt.", Definition.RequiredPermission, "INVALID_ARGS");
        }

        IReadOnlyList<InstalledAppEntry> apps = await appCatalog.GetInstalledAppsAsync(false, cancellationToken).ConfigureAwait(false);
        InstalledAppEntry? match = apps.FirstOrDefault(a => string.Equals(a.DisplayName, name, StringComparison.OrdinalIgnoreCase))
                                ?? apps.FirstOrDefault(a => a.DisplayName.Contains(name, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            return new AiToolResult(toolCall.CallId, Definition.Name, false, $"Anwendung „{name}“ wurde nicht im Katalog gefunden.", Definition.RequiredPermission, "NOT_FOUND");
        }

        bool ok = launcher.TryLaunchApp(match, out string error);
        return ok
            ? new AiToolResult(toolCall.CallId, Definition.Name, true, $"„{match.DisplayName}“ wurde gestartet.", Definition.RequiredPermission)
            : new AiToolResult(toolCall.CallId, Definition.Name, false, error, Definition.RequiredPermission, "LAUNCH_FAILED");
    }
}

public sealed class SearchMemoryTool(IMemoryStore memoryStore) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "search_memory",
        "Durchsucht autorisierte lokale Nox-Gedächtniseinträge.",
        PermissionLevel.Level0ReadInfo,
        "{\"type\":\"object\",\"properties\":{\"query\":{\"type\":\"string\"}}}");

    public async Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        string query = SearchInstalledAppsTool.ReadJsonString(toolCall.ArgumentsJson, "query");
        IReadOnlyList<MemoryItem> items = await memoryStore.GetMemoriesAsync(string.IsNullOrWhiteSpace(query) ? null : query, cancellationToken).ConfigureAwait(false);
        string output = items.Count == 0
            ? "Keine passenden lokalen Gedächtniseinträge gefunden."
            : string.Join("\n", items.Take(8).Select(i => $"- [{i.Category}] {i.Title}: {i.Content}"));
        return new AiToolResult(toolCall.CallId, Definition.Name, true, output, Definition.RequiredPermission);
    }
}

public sealed class GetRunningProcessesTool(IProcessMonitor processMonitor) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "get_running_processes",
        "Listet die aktuell speicherintensivsten laufenden Windows-Prozesse (nur lesen).",
        PermissionLevel.Level0ReadInfo,
        "{\"type\":\"object\",\"properties\":{\"limit\":{\"type\":\"integer\"}}}");

    public Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<RunningProcessInfo> procs = processMonitor.GetRunningProcesses(12);
        string output = procs.Count == 0
            ? "Keine Prozesse ermittelbar."
            : string.Join("\n", procs.Select(p =>
                string.Create(CultureInfo.GetCultureInfo("de-DE"), $"- {p.ProcessName} (PID {p.ProcessId}): {p.WorkingSetBytes / (1024d * 1024d):0.0} MB RAM")));
        return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, true, output, Definition.RequiredPermission));
    }
}

public sealed class AnalyzeResourcesTool(IHardwareMonitor monitor, IProcessMonitor processMonitor) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "analyze_resources",
        "Analysiert den realen RAM-/CPU-/Speicherverbrauch inkl. konkreter Hinweise ohne Fake-Cleaner.",
        PermissionLevel.Level0ReadInfo,
        "{}");

    public async Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        SystemTelemetrySnapshot snap = await monitor.CaptureSnapshotAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<RunningProcessInfo> top = processMonitor.GetRunningProcesses(5);
        List<string> notes = [];

        if (snap.Memory.UsagePercent >= 80)
            notes.Add("Hohe RAM-Auslastung (≥ 80 %). Nicht benötigte Browser-Tabs oder IDEs prüfen.");
        else if (snap.Memory.UsagePercent >= 65)
            notes.Add("Mittlere RAM-Auslastung. Auf 8-GB-Systemen empfiehlt sich bei Spielen das Profil ‚Gaming‘ oder ‚Eco‘.");
        else
            notes.Add("RAM-Auslastung im entspannten Bereich.");

        if (snap.Cpu.UsagePercent >= 75)
            notes.Add("CPU stark ausgelastet — aktive Hintergrundprozesse prüfen.");

        DiskSnapshot? cDrive = snap.Disks.Count > 0 ? snap.Disks[0] : null;
        if (cDrive is not null && cDrive.UsagePercent >= 85)
            notes.Add($"Laufwerk {cDrive.DriveName} ist zu {cDrive.UsagePercent:0}% belegt.");

        string topText = string.Join("\n", top.Select(p =>
            string.Create(CultureInfo.GetCultureInfo("de-DE"), $"• {p.ProcessName}: {p.WorkingSetBytes / (1024d * 1024d):0.0} MB")));

        string output = string.Create(CultureInfo.GetCultureInfo("de-DE"),
            $"Analyse ({DateTime.Now:HH:mm}):\nCPU: {snap.Cpu.UsagePercent:0.0}% | RAM: {snap.Memory.UsagePercent:0.0}% | Nox: {snap.NoxProcessWorkingSetBytes / (1024d * 1024d):0.0} MB\n\nBewertung:\n{string.Join("\n", notes.Select(n => "• " + n))}\n\nGrößte Verbraucher:\n{topText}");
        return new AiToolResult(toolCall.CallId, Definition.Name, true, output, Definition.RequiredPermission);
    }
}

public sealed class SearchAuthorizedFilesTool(Func<IReadOnlyList<string>> getAuthorizedFolders) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "search_authorized_files",
        "Sucht Dateien ausschließlich innerhalb autorisierter Ordner (PathGuard-geschützt).",
        PermissionLevel.Level0ReadInfo,
        "{\"type\":\"object\",\"properties\":{\"query\":{\"type\":\"string\"}},\"required\":[\"query\"]}");

    public Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        string query = SearchInstalledAppsTool.ReadJsonString(toolCall.ArgumentsJson, "query");
        IReadOnlyList<string> roots = getAuthorizedFolders();
        if (roots.Count == 0)
        {
            return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, true, "Keine autorisierten Ordner konfiguriert.", Definition.RequiredPermission));
        }

        List<string> hits = [];
        foreach (string root in roots.Where(Directory.Exists))
        {
            try
            {
                foreach (string file in Directory.EnumerateFiles(root, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 3 }))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!PathGuard.TryResolveSafePath(root, file, out string safePath, out _)) continue;
                    string name = Path.GetFileName(safePath);
                    if (string.IsNullOrWhiteSpace(query) || name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        hits.Add(safePath);
                        if (hits.Count >= 15) break;
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { }
            if (hits.Count >= 15) break;
        }

        string output = hits.Count == 0
            ? $"Keine Dateien für „{query}“ in {roots.Count} autorisierten Ordner(n) gefunden."
            : string.Join("\n", hits.Select(h => "- " + h));
        return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, true, output, Definition.RequiredPermission));
    }
}

public sealed class AnalyzeProjectFolderTool(Func<IReadOnlyList<string>> getAuthorizedFolders) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "analyze_project_folder",
        "Erstellt eine schreibgeschützte Übersicht eines autorisierten Projektordners.",
        PermissionLevel.Level0ReadInfo,
        "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"}}}");

    public Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        string candidate = SearchInstalledAppsTool.ReadJsonString(toolCall.ArgumentsJson, "path");
        IReadOnlyList<string> roots = getAuthorizedFolders();
        if (string.IsNullOrWhiteSpace(candidate))
        {
            candidate = roots.Count > 0 ? roots[0] : string.Empty;
        }

        bool allowed = roots.Any(r => PathGuard.TryResolveSafePath(r, candidate, out _, out _));
        if (!allowed || !Directory.Exists(candidate))
        {
            return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, false,
                "Projektordner liegt nicht in den autorisierten Ordnern oder existiert nicht.",
                Definition.RequiredPermission, "PATH_NOT_AUTHORIZED"));
        }

        Dictionary<string, int> byExt = new(StringComparer.OrdinalIgnoreCase);
        int totalFiles = 0;
        foreach (string file in Directory.EnumerateFiles(candidate, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 4 }))
        {
            if (file.Contains("\\bin\\", StringComparison.OrdinalIgnoreCase) || file.Contains("\\obj\\", StringComparison.OrdinalIgnoreCase) || file.Contains("\\.git\\", StringComparison.OrdinalIgnoreCase))
                continue;
            totalFiles++;
            string ext = Path.GetExtension(file);
            if (string.IsNullOrEmpty(ext)) ext = "(ohne)";
            byExt[ext] = byExt.GetValueOrDefault(ext) + 1;
            if (totalFiles >= 2000) break;
        }

        string topExt = string.Join(", ", byExt.OrderByDescending(k => k.Value).Take(8).Select(k => $"{k.Key}: {k.Value}"));
        return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, true,
            $"Ordner: {candidate}\nDateien (ohne bin/obj/.git): {totalFiles}\nDateitypen: {topExt}",
            Definition.RequiredPermission));
    }
}

public sealed class OpenWindowsSettingsTool(IProcessLauncher launcher) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "open_windows_settings",
        "Öffnet eine validierte ms-settings:-Seite in den Windows-Einstellungen (Level 1).",
        PermissionLevel.Level1SafeLocal,
        "{\"type\":\"object\",\"properties\":{\"uri\":{\"type\":\"string\"}}}");

    public Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        string uri = SearchInstalledAppsTool.ReadJsonString(toolCall.ArgumentsJson, "uri");
        if (string.IsNullOrWhiteSpace(uri)) uri = "ms-settings:";
        bool ok = launcher.TryOpenWindowsSettings(uri, out string err);
        return Task.FromResult(ok
            ? new AiToolResult(toolCall.CallId, Definition.Name, true, $"Windows-Einstellungen geöffnet ({uri}).", Definition.RequiredPermission)
            : new AiToolResult(toolCall.CallId, Definition.Name, false, err, Definition.RequiredPermission, "INVALID_URI"));
    }
}

public sealed class ReadErrorLogsTool(NoxPaths paths) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "read_error_logs",
        "Liest die letzten secret-bereinigten Nox-Protokolleinträge aus.",
        PermissionLevel.Level0ReadInfo,
        "{}");

    public Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(paths.LogsDirectory))
        {
            return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, true, "Noch keine Protokolldateien vorhanden.", Definition.RequiredPermission));
        }

        FileInfo? latest = new DirectoryInfo(paths.LogsDirectory).GetFiles("*.jsonl").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
        if (latest is null)
        {
            return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, true, "Keine JSONL-Protokolle gefunden.", Definition.RequiredPermission));
        }

        string[] lines = File.ReadAllLines(latest.FullName);
        string tail = string.Join("\n", lines.TakeLast(12).Select(SecretRedactor.Redact));
        return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, true, $"Protokoll {latest.Name} ({lines.Length} Zeilen, Auszug):\n{tail}", Definition.RequiredPermission));
    }
}

public sealed class DiagnoseNoxTool(NoxPaths paths, IModuleRegistry moduleRegistry, IAutostartService autostart) : INoxTool
{
    public AiToolDefinition Definition { get; } = new(
        "diagnose_nox",
        "Prüft Konfiguration, Datenbank, Logs, Autostart und registrierte Nox-Module.",
        PermissionLevel.Level0ReadInfo,
        "{}");

    public Task<AiToolResult> ExecuteAsync(AiToolCall toolCall, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<NoxModuleDescriptor> mods = moduleRegistry.GetModules();
        string output =
            $"Nox Eigendiagnose ({NoxConstants.AppVersion}):\n" +
            $"• Konfiguration: {(File.Exists(paths.SettingsFilePath) ? "OK" : "fehlt")} ({paths.SettingsFilePath})\n" +
            $"• SQLite-Datenbank: {(File.Exists(paths.DatabaseFilePath) ? "OK" : "fehlt")}\n" +
            $"• Log-Ordner: {(Directory.Exists(paths.LogsDirectory) ? "OK" : "fehlt")}\n" +
            $"• Crash-Log vorhanden: {(File.Exists(Path.Combine(paths.LogsDirectory, "startup-crash.log")) ? "JA (prüfen!)" : "Nein")}\n" +
            $"• Autostart: {(autostart.IsEnabled() ? "Aktiv" : "Deaktiviert (Standard)")}\n" +
            $"• Registrierte Module: {mods.Count}\n" +
            string.Join("\n", mods.Take(10).Select(m => $"  - {m.DisplayName} v{m.Version}: {m.Status} ({m.HealthMessage})"));
        return Task.FromResult(new AiToolResult(toolCall.CallId, Definition.Name, true, output, Definition.RequiredPermission));
    }
}
