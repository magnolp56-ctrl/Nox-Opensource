using System.Diagnostics;
using System.Text.Json;
using Nox.Contracts;
using Nox.Contracts.Agents;
using Nox.Contracts.Security;
using Nox.Security;

namespace Nox.Platform.Windows;

/// <summary>
/// V6.2 Modularer MCP-Client (Model Context Protocol, StdIO JSON-RPC 2.0, Spez. 2025-03-26).
/// Baut niemals ungefragt Verbindungen auf; jeder Tool-Aufruf läuft zwingend über den PermissionBroker
/// und wird mit SecretRedactor &amp; PromptInjectionGuard abgesichert.
/// </summary>
public sealed class McpStdioClient : IDisposable
{
    private readonly NoxMcpServerConfig _config;
    private readonly IPermissionBroker _permissionBroker;
    private Process? _process;
    private int _nextId;
    private int _callInProgress;
    private bool _ready;

    public bool IsConnected => _ready && _process is { HasExited: false };
    public NoxMcpServerConfig Config => _config;
    public IReadOnlyList<NoxMcpToolInfo> DiscoveredTools { get; private set; } = [];
    public IReadOnlyList<NoxMcpResourceInfo> DiscoveredResources { get; private set; } = [];

    public McpStdioClient(NoxMcpServerConfig config, IPermissionBroker permissionBroker)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _permissionBroker = permissionBroker ?? throw new ArgumentNullException(nameof(permissionBroker));
    }

    public async Task<(bool Ok, string Message)> ConnectAndDiscoverAsync(CancellationToken cancellationToken = default)
    {
        if (_process is not null) return (false, "Server bereits gestartet.");
        if (!_config.Enabled)
            return (false, "MCP-Server ist deaktiviert.");
        if (!_config.IsLocalStdio || !string.Equals(_config.Transport, "stdio", StringComparison.OrdinalIgnoreCase))
            return (false, "Remote-MCP ist deaktiviert. Nox unterstützt lokale StdIO-Server.");
        if (string.IsNullOrWhiteSpace(_config.CommandOrUrl))
            return (false, "Kein Startbefehl angegeben.");

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var psi = new ProcessStartInfo(_config.CommandOrUrl)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                StandardInputEncoding = new System.Text.UTF8Encoding(false),
                StandardOutputEncoding = System.Text.Encoding.UTF8,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            if (!string.IsNullOrWhiteSpace(_config.Arguments))
            {
                foreach (string arg in SplitCommandLineArguments(_config.Arguments))
                    psi.ArgumentList.Add(arg);
            }

            _process = Process.Start(psi);
            if (_process is null) return (false, "MCP-Prozess konnte nicht gestartet werden.");

            _process.BeginErrorReadLine();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_config.TimeoutSeconds, 3, 60)));

            string? initResp = await SendRpcAsync("initialize", new
            {
                protocolVersion = NoxConstants.McpProtocolVersion,
                capabilities = new { },
                clientInfo = new { name = "Nox", version = NoxConstants.AppVersion }
            }, timeoutCts.Token).ConfigureAwait(false);

            JsonElement init = GetResult(initResp);
            if (!init.TryGetProperty("protocolVersion", out var version) ||
                version.GetString() != NoxConstants.McpProtocolVersion ||
                !init.TryGetProperty("capabilities", out var caps) || caps.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("MCP-Protokollversion oder Serverfähigkeiten ungültig.");

            await SendNotificationAsync("notifications/initialized", timeoutCts.Token).ConfigureAwait(false);
            if (caps.TryGetProperty("tools", out _))
            {
                string? toolsResp = await SendRpcAsync("tools/list", new { }, timeoutCts.Token).ConfigureAwait(false);
                DiscoveredTools = ParseTools(GetResult(toolsResp).GetProperty("tools"));
            }
            if (caps.TryGetProperty("resources", out _))
            {
                string? resResp = await SendRpcAsync("resources/list", new { }, timeoutCts.Token).ConfigureAwait(false);
                DiscoveredResources = ParseResources(GetResult(resResp).GetProperty("resources"));
            }
            _ready = true;
            return (true, $"Verbunden · {DiscoveredTools.Count} Werkzeug(e), {DiscoveredResources.Count} Ressource(n).");
        }
        catch (Exception ex)
        {
            Disconnect();
            return (false, SecretRedactor.Redact($"MCP-Verbindungsfehler: {ex.Message}"));
        }
    }

    public async Task<(bool Ok, string Output)> CallToolAsync(
        string toolName,
        string argumentsJson,
        PermissionLevel userCeiling,
        bool userConfirmed = false,
        CancellationToken cancellationToken = default)
    {
        if (!IsConnected)
            return (false, "MCP-Server ist nicht verbunden.");

        PermissionLevel ceiling = (PermissionLevel)Math.Min((int)userCeiling, (int)_config.MaxPermissionCeiling);
        PermissionDecision decision = _permissionBroker.Evaluate(
            new PermissionRequest(
                ActionId: $"mcp:{_config.ServerId}:{toolName}",
                Description: $"MCP-Werkzeug ‚{toolName}‘ auf ‚{_config.DisplayName}‘",
                RequiredLevel: PermissionLevel.Level2AuthorizedFileOrApp,
                Initiator: "Nox.McpHub",
                TargetResource: _config.ServerId,
                IsUntrustedOrigin: !userConfirmed),
            ceiling,
            userConfirmed);

        if (!decision.IsAllowed)
            return (false, decision.Reason);

        if (ceiling < PermissionLevel.Level2AuthorizedFileOrApp)
            return (false, "MCP-Berechtigungsgrenze unterschritten.");
        if (Interlocked.Exchange(ref _callInProgress, 1) != 0)
            return (false, "Ein Werkzeugaufruf läuft bereits.");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_config.TimeoutSeconds, 3, 60)));
            using var argsDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
            string resp = await SendRpcAsync("tools/call", new { name = toolName, arguments = argsDoc.RootElement }, timeout.Token).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(resp);
            bool ok = doc.RootElement.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object &&
                      result.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array &&
                      (!result.TryGetProperty("isError", out var error) || error.ValueKind == JsonValueKind.False);
            return (ok, PromptInjectionGuard.WrapUntrustedContent($"mcp:{_config.ServerId}/{toolName}", SecretRedactor.Redact(resp)));
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or InvalidOperationException or JsonException or InvalidDataException)
        {
            Disconnect();
            return (false, "MCP-Aufruf abgebrochen oder Antwort ungültig. Verbindung getrennt.");
        }
        finally
        {
            Volatile.Write(ref _callInProgress, 0);
        }
    }

    private static JsonElement GetResult(string? response)
    {
        if (response is null || !JsonSerializer.Deserialize<JsonElement>(response).TryGetProperty("result", out var result))
            throw new InvalidDataException("MCP-Antwort ohne Ergebnis.");
        return result;
    }

    private const int MaxResponseLineChars = 2 * 1024 * 1024;

    private static async Task<string> ReadLineBoundedAsync(StreamReader reader, CancellationToken ct)
    {
        var sb = new System.Text.StringBuilder();
        char[] single = new char[1];
        while (true)
        {
            int read = await reader.ReadAsync(single.AsMemory(0, 1), ct).ConfigureAwait(false);
            if (read == 0)
            {
                if (sb.Length == 0) throw new EndOfStreamException("MCP-Server hat die Verbindung beendet.");
                return sb.ToString();
            }

            char ch = single[0];
            if (ch == '\n')
            {
                if (sb.Length > 0 && sb[^1] == '\r') sb.Length--;
                return sb.ToString();
            }

            if (sb.Length >= MaxResponseLineChars)
                throw new InvalidDataException("MCP-Antwortzeile überschreitet das Sicherheitslimit (2 MiB).");

            sb.Append(ch);
        }
    }

    private async Task<string> SendRpcAsync(string method, object? paramsObj, CancellationToken ct)
    {
        var process = _process ?? throw new InvalidOperationException("MCP-Verbindung getrennt.");
        int id = Interlocked.Increment(ref _nextId);
        string line = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = paramsObj });
        await process.StandardInput.WriteLineAsync(line.AsMemory(), ct).ConfigureAwait(false);
        await process.StandardInput.FlushAsync(ct).ConfigureAwait(false);
        while (true)
        {
            string response = await ReadLineBoundedAsync(process.StandardOutput, ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("jsonrpc", out var rpc) || rpc.GetString() != "2.0")
                throw new InvalidDataException("Ungültige JSON-RPC-Antwort.");
            if (!root.TryGetProperty("id", out var responseId) && root.TryGetProperty("method", out _)) continue;
            if (responseId.ValueKind != JsonValueKind.Number || !responseId.TryGetInt32(out int actual) || actual != id ||
                root.TryGetProperty("error", out _) == root.TryGetProperty("result", out _))
                throw new InvalidDataException("MCP-Antwort passt nicht zur Anfrage.");
            return response;
        }
    }

    private async Task SendNotificationAsync(string method, CancellationToken ct)
    {
        if (_process is null) return;
        string line = JsonSerializer.Serialize(new { jsonrpc = "2.0", method });
        await _process.StandardInput.WriteLineAsync(line.AsMemory(), ct).ConfigureAwait(false);
        await _process.StandardInput.FlushAsync(ct).ConfigureAwait(false);
    }

    private List<NoxMcpToolInfo> ParseTools(JsonElement tools)
    {
        List<NoxMcpToolInfo> list = [];
        foreach (var t in tools.EnumerateArray())
        {
            string? name = t.GetProperty("name").GetString();
            if (string.IsNullOrWhiteSpace(name)) throw new InvalidDataException("MCP-Werkzeug ohne Namen.");
            string desc = t.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "";
            list.Add(new NoxMcpToolInfo(_config.ServerId, name, desc, t.GetProperty("inputSchema").GetRawText()));
        }
        return list;
    }

    private List<NoxMcpResourceInfo> ParseResources(JsonElement resources)
    {
        List<NoxMcpResourceInfo> list = [];
        foreach (var r in resources.EnumerateArray())
        {
            string? uri = r.GetProperty("uri").GetString();
            if (string.IsNullOrWhiteSpace(uri)) throw new InvalidDataException("MCP-Ressource ohne URI.");
            string name = r.TryGetProperty("name", out var n) ? n.GetString() ?? uri : uri;
            string? mime = r.TryGetProperty("mimeType", out var m) ? m.GetString() : null;
            list.Add(new NoxMcpResourceInfo(_config.ServerId, uri, name, mime));
        }
        return list;
    }

    public static List<string> SplitCommandLineArguments(string raw)
    {
        List<string> args = [];
        bool inQuotes = false;
        var current = new System.Text.StringBuilder();
        for (int i = 0; i < raw.Length; i++)
        {
            char ch = raw[i];
            if (ch == '\\' && i + 1 < raw.Length && raw[i + 1] == '"')
            {
                current.Append('"');
                i++;
                continue;
            }
            if (ch == '"') { inQuotes = !inQuotes; continue; }
            if (char.IsWhiteSpace(ch) && !inQuotes)
            {
                if (current.Length > 0) { args.Add(current.ToString()); current.Clear(); }
                continue;
            }
            current.Append(ch);
        }
        if (current.Length > 0) args.Add(current.ToString());
        return args;
    }

    public void Disconnect()
    {
        try
        {
            if (_process is { HasExited: false }) _process.Kill(entireProcessTree: true);
        }
        catch { }
        try { _process?.Dispose(); } catch { }
        _process = null;
        _ready = false;
        DiscoveredTools = [];
        DiscoveredResources = [];
    }

    public void Dispose() => Disconnect();
}
