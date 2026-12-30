using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Nox.Contracts;
using Nox.Contracts.Platform;
using Nox.Core;
using Nox.Intelligence;
using Nox.Security;

namespace Nox.McpServer;

/// <summary>
/// Eigenständiger lokaler Nox MCP Server (StdIO JSON-RPC 2.0, Spez. 2025-03-26).
/// - Standardmäßig KEIN Netzwerk-Listener, rein lokales StdIO.
/// - Ausschließlich risikoarme Read-Only-Werkzeuge (Default Deny).
/// - Keine Shell-Ausführung, keine unbeschränkten Dateizugriffe, keine Rechteerweiterung.
/// </summary>
public static class Program
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static async Task<int> Main(string[] args)
    {
        string? repoArg = args.FirstOrDefault(a => a.StartsWith("--repo=", StringComparison.OrdinalIgnoreCase));
        string authorizedRepo = repoArg is not null ? repoArg["--repo=".Length..].Trim('"') : string.Empty;
        string localNoxDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nox");

        Console.InputEncoding = new System.Text.UTF8Encoding(false);
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        var router = new NoxMcpRouter();
        router.RegisterNativeReadOnlyCatalog();
        var inspector = new NoxMcpInspector();
        var gateway = new NoxMcpGateway(router, new PermissionBroker(new InMemoryAuditSink()), inspector);
        string session = Guid.NewGuid().ToString("N");
        bool negotiated = false, ready = false;
        const string healthUri = "nox://status/health";

        while (await Console.In.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            JsonElement? id = null;
            try
            {
                var root = JsonSerializer.Deserialize<JsonElement>(line);
                if (root.ValueKind != JsonValueKind.Object || GetString(root, "jsonrpc") != "2.0" ||
                    GetString(root, "method") is not { } method)
                {
                    await WriteErrorAsync(null, -32600, "Ungültige JSON-RPC-Anfrage.").ConfigureAwait(false);
                    continue;
                }

                if (!root.TryGetProperty("id", out var requestId))
                {
                    if (method == "notifications/initialized" && negotiated) ready = true;
                    continue;
                }
                if (requestId.ValueKind != JsonValueKind.String && !IsInteger(requestId))
                {
                    await WriteErrorAsync(null, -32600, "Ungültige Anfrage-ID.").ConfigureAwait(false);
                    continue;
                }

                id = requestId;
                root.TryGetProperty("params", out var parameters);
                if (method == "ping")
                {
                    await WriteResultAsync(id, new { }).ConfigureAwait(false);
                    continue;
                }
                if (method == "initialize")
                {
                    if (negotiated || GetString(parameters, "protocolVersion") is null ||
                        !parameters.TryGetProperty("clientInfo", out var info) || GetString(info, "name") is null ||
                        GetString(info, "version") is null || !parameters.TryGetProperty("capabilities", out var caps) ||
                        caps.ValueKind != JsonValueKind.Object)
                    {
                        await WriteErrorAsync(id, -32602, "Ungültige oder wiederholte Initialisierung.").ConfigureAwait(false);
                        continue;
                    }
                    negotiated = true;
                    await WriteResultAsync(id, new
                    {
                        protocolVersion = NoxConstants.McpProtocolVersion,
                        capabilities = new { tools = new { listChanged = false }, resources = new { listChanged = false } },
                        serverInfo = new { name = "Nox.McpServer", version = NoxConstants.AppVersion }
                    }).ConfigureAwait(false);
                    continue;
                }

                if (!ready)
                {
                    await WriteErrorAsync(id, -32002, "MCP-Sitzung noch nicht initialisiert.").ConfigureAwait(false);
                    continue;
                }
                if (method == "tools/list")
                {
                    var tools = router.GetAllTools().Select(t => new
                    {
                        name = t.ToolId, description = t.Description,
                        inputSchema = JsonSerializer.Deserialize<JsonElement>(t.InputSchemaJson)
                    });
                    await WriteResultAsync(id, new { tools }).ConfigureAwait(false);
                    continue;
                }

                if (method == "resources/list")
                {
                    await WriteResultAsync(id, new
                    {
                        resources = new[] { new { uri = healthUri, name = "Nox Health Snapshot", mimeType = "application/json" } }
                    }).ConfigureAwait(false);
                    continue;
                }

                bool readHealth = method == "resources/read";
                if (readHealth && GetString(parameters, "uri") != healthUri)
                {
                    await WriteErrorAsync(id, -32002, "Ressource nicht gefunden.").ConfigureAwait(false);
                    continue;
                }
                if (!readHealth && method != "tools/call")
                {
                    await WriteErrorAsync(id, -32601, "Unbekannte MCP-Methode.").ConfigureAwait(false);
                    continue;
                }

                string tool = readHealth ? "nox.diagnostics.get_health" : GetString(parameters, "name") ?? "";
                string correlation = Guid.NewGuid().ToString("N");
                // Der lokale Prozess legt Identität, Sitzung, Projekt und Berechtigungsgrenze fest.
                // Alle sieben nativen Werkzeuge haben ein leeres Eingabeschema.
                if (tool.Length is 0 or > 128 ||
                    (parameters.TryGetProperty("arguments", out var input) &&
                     (input.ValueKind != JsonValueKind.Object || input.EnumerateObject().Any())))
                {
                    inspector.Record(correlation, session, "stdio", method, false, 0, "INVALID_SCHEMA");
                    await WriteErrorAsync(id, -32602, "Ungültige Werkzeugparameter.").ConfigureAwait(false);
                    continue;
                }

                var request = new McpGatewayRequest(correlation, session, "stdio", McpTrustLevel.Unverified,
                    tool, "{}", string.IsNullOrEmpty(authorizedRepo) ? null : "nox", PermissionLevel.Level0ReadInfo, false);
                var decision = gateway.Authorize(request);
                if (!decision.Allowed || decision.Contract is not { IsNative: true } contract ||
                    !contract.Flags.HasFlag(McpToolFlags.ReadOnly))
                {
                    await WriteErrorAsync(id, -32602, "Default Deny: Werkzeug nicht freigegeben.").ConfigureAwait(false);
                    continue;
                }

                var timer = Stopwatch.StartNew();
                (bool ok, string text) = ExecuteReadOnlyTool(contract.ToolId, authorizedRepo, localNoxDir);
                string safeText = SecretRedactor.Redact(text);
                if (!ok || !MatchesOutput(contract, safeText))
                {
                    inspector.Record(correlation, session, "stdio", contract.ToolId, false, timer.ElapsedMilliseconds, "INVALID_OUTPUT");
                    await WriteErrorAsync(id, -32603, "Ungültiges Werkzeugergebnis.").ConfigureAwait(false);
                    continue;
                }
                inspector.Record(correlation, session, "stdio", contract.ToolId, true, timer.ElapsedMilliseconds, "OK");
                if (readHealth)
                    await WriteResultAsync(id, new { contents = new[] { new { uri = healthUri, mimeType = "application/json", text = safeText } } }).ConfigureAwait(false);
                else
                    await WriteResultAsync(id, new { content = new[] { new { type = "text", text = safeText } }, isError = false }).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                await WriteErrorAsync(id, -32700, "Ungültiges JSON.").ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                await WriteErrorAsync(id, -32603, "Lokale Daten sind nicht zugänglich.").ConfigureAwait(false);
            }
        }

        return 0;
    }

    private static string? GetString(JsonElement obj, string property) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool IsInteger(JsonElement id) => id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out _);

    private static bool MatchesOutput(McpToolContract contract, string json)
    {
        using var doc = JsonDocument.Parse(json);
        using var schema = JsonDocument.Parse(contract.OutputSchemaJson);
        return schema.RootElement.GetProperty("type").GetString() switch
        {
            "object" => doc.RootElement.ValueKind == JsonValueKind.Object,
            "array" => doc.RootElement.ValueKind == JsonValueKind.Array,
            _ => false
        };
    }

    private static (bool Ok, string Output) ExecuteReadOnlyTool(string toolName, string authorizedRepo, string localNoxDir)
    {
        switch (toolName)
        {
            case "nox.system.get_info":
                return (true, JsonSerializer.Serialize(new
                {
                    os = RuntimeInformation.OSDescription,
                    architecture = RuntimeInformation.OSArchitecture.ToString(),
                    processorCount = Environment.ProcessorCount,
                    dotnet = RuntimeInformation.FrameworkDescription,
                    machine = Environment.MachineName
                }));

            case "nox.system.get_memory":
                GCMemoryInfo gc = GC.GetGCMemoryInfo();
                return (true, JsonSerializer.Serialize(new
                {
                    totalAvailableMb = Math.Round(gc.TotalAvailableMemoryBytes / 1024d / 1024d, 1),
                    serverHeapMb = Math.Round(GC.GetTotalMemory(false) / 1024d / 1024d, 2)
                }));

            case "nox.project.list":
                if (string.IsNullOrWhiteSpace(authorizedRepo)) return (true, "[]");
                bool exists = Directory.Exists(authorizedRepo);
                return (true, JsonSerializer.Serialize(new[]
                {
                    new { id = "nox", name = "Nox", authorizedPath = authorizedRepo, exists }
                }));

            case "nox.project.get_status":
                if (!Directory.Exists(authorizedRepo))
                    return (true, JsonSerializer.Serialize(new { exists = false, message = "Autorisiertes Repo nicht gefunden." }));
                int csCount = 0, projCount = 0;
                foreach (var file in NoxPaths.EnumerateSourceFiles(authorizedRepo))
                {
                    if (file.Extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase)) projCount++;
                    else csCount++;
                }
                return (true, JsonSerializer.Serialize(new { exists = true, authorizedRepo, projects = projCount, sourceFiles = csCount }));

            case "nox.diagnostics.get_health":
                bool explorerActive = Process.GetProcessesByName("explorer").Length > 0;
                bool settingsExists = File.Exists(Path.Combine(localNoxDir, "config", "settings.json"));
                bool dbExists = File.Exists(Path.Combine(localNoxDir, "data", "nox-memory.db"));
                bool crashLog = File.Exists(Path.Combine(localNoxDir, "logs", "startup-crash.log"));
                return (true, JsonSerializer.Serialize(new { explorerActive, settingsExists, dbExists, startupCrashLogExists = crashLog }));

            case "nox.evolution.get_version":
                return (true, JsonSerializer.Serialize(new
                {
                    product = NoxConstants.ProductName,
                    version = NoxConstants.AppVersion,
                    contractVersion = NoxConstants.ContractVersion,
                    mcpProtocolVersion = NoxConstants.McpProtocolVersion
                }));

            case "nox.evolution.get_proposals":
                return (true, JsonSerializer.Serialize(NoxSelfAnalysisEngine.AnalyzeDetailed(authorizedRepo)
                    .Select(p => new { id = p.ProposalId, priority = p.Priority.ToString(), title = p.Title, requiresApproval = true })));

            default:
                return (false, $"Default Deny: Werkzeug ‚{toolName}‘ ist im Nox MCP Server nicht registriert.");
        }
    }

    private static async Task WriteResultAsync(object? id, object result)
    {
        string json = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }, JsonOpts);
        await Console.Out.WriteLineAsync(json).ConfigureAwait(false);
        await Console.Out.FlushAsync().ConfigureAwait(false);
    }

    private static async Task WriteErrorAsync(object? id, int code, string message)
    {
        string json = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, error = new { code, message } }, JsonOpts);
        await Console.Out.WriteLineAsync(json).ConfigureAwait(false);
        await Console.Out.FlushAsync().ConfigureAwait(false);
    }
}
