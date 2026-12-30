using System.Diagnostics;
using System.Text.Json;
using Nox.Contracts;
using Nox.Contracts.Agents;
using Nox.Contracts.Security;
using Nox.Core;
using Nox.Intelligence;
using Nox.Platform.Windows;
using Nox.Security;
using Xunit;

namespace Nox.IntegrationTests;

public sealed class V70McpServerIntegrationTests
{
    private sealed class NoOpAuditSink : IAuditSink
    {
        public void Record(AuditEntry entry) { }
        public IReadOnlyList<AuditEntry> GetRecent(int maxCount = 100) => [];
    }

    [Fact]
    public async Task NativeNoxMcpServerEndToEndStdioHandshakeAndToolCallsWork()
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "Nox.McpServer.exe");
        Assert.True(File.Exists(exe), $"Nox.McpServer.exe nicht gefunden: {exe}");
        string? repo = NoxPaths.FindSourceRoot();
        Assert.NotNull(repo);

        var cfg = new NoxMcpServerConfig(
            "nox-native-e2e", "Nox.McpServer", "stdio", exe,
            $"--repo=\"{repo}\"",
            Enabled: true, IsLocalStdio: true, PermissionLevel.Level2AuthorizedFileOrApp, TimeoutSeconds: 15);

        using var client = new McpStdioClient(cfg, new PermissionBroker(new NoOpAuditSink()));
        var (ok, msg) = await client.ConnectAndDiscoverAsync();
        Assert.True(ok, msg);
        Assert.Equal(7, client.DiscoveredTools.Count);
        Assert.Contains(client.DiscoveredTools, t => t.ToolName == "nox.system.get_info");
        Assert.Contains(client.DiscoveredTools, t => t.ToolName == "nox.evolution.get_version");
        Assert.Single(client.DiscoveredResources);

        var (verOk, verOut) = await client.CallToolAsync("nox.evolution.get_version", "{}", PermissionLevel.Level2AuthorizedFileOrApp, userConfirmed: true);
        Assert.True(verOk, verOut);
        JsonElement version = ReadToolPayload(verOut);
        Assert.Equal(NoxConstants.AppVersion, version.GetProperty("version").GetString());
        Assert.Equal(NoxConstants.ContractVersion, version.GetProperty("contractVersion").GetString());
        Assert.Equal(NoxConstants.McpProtocolVersion, version.GetProperty("mcpProtocolVersion").GetString());

        var (projOk, projOut) = await client.CallToolAsync("nox.project.get_status", "{}", PermissionLevel.Level2AuthorizedFileOrApp, userConfirmed: true);
        Assert.True(projOk, projOut);
        JsonElement status = ReadToolPayload(projOut);
        Assert.True(status.GetProperty("exists").GetBoolean());
        Assert.Equal(repo, status.GetProperty("authorizedRepo").GetString());

        // Unbekanntes Tool wird per Default Deny abgelehnt
        var (badOk, badOut) = await client.CallToolAsync("nox.shell.exec", "{}", PermissionLevel.Level2AuthorizedFileOrApp, userConfirmed: true);
        Assert.False(badOk);
        Assert.Contains("Default Deny", badOut);

        var (schemaOk, schemaOut) = await client.CallToolAsync("nox.project.get_status", """{"path":"other"}""",
            PermissionLevel.Level2AuthorizedFileOrApp, userConfirmed: true);
        Assert.False(schemaOk);
        Assert.Contains("-32602", schemaOut);
        Assert.DoesNotContain("authorizedRepo", schemaOut);

        var (ceilingOk, _) = await client.CallToolAsync("nox.system.get_info", "{}",
            PermissionLevel.Level0ReadInfo, userConfirmed: true);
        Assert.False(ceilingOk);
        client.Disconnect();
        Assert.False(client.IsConnected);
        Assert.Empty(client.DiscoveredTools);
        Assert.Empty(client.DiscoveredResources);
    }

    private static JsonElement ReadToolPayload(string output)
    {
        Assert.StartsWith("<untrusted_data ", output);
        Assert.EndsWith("</untrusted_data>", output);
        string rpc = output[(output.IndexOf('\n') + 1)..output.LastIndexOf('\n')];
        var result = JsonSerializer.Deserialize<JsonElement>(rpc).GetProperty("result");
        Assert.False(result.GetProperty("isError").GetBoolean());
        return JsonSerializer.Deserialize<JsonElement>(result.GetProperty("content")[0].GetProperty("text").GetString()!);
    }

    [Fact]
    public async Task ServerRequiresHandshakeAndKeepsProjectAccessOptIn()
    {
        var startInfo = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "Nox.McpServer.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true,
            StandardInputEncoding = new System.Text.UTF8Encoding(false),
            StandardOutputEncoding = System.Text.Encoding.UTF8
        };
        using var server = Process.Start(startInfo)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        async Task<JsonElement> SendAsync(string id, string method, object parameters)
        {
            string line = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = parameters });
            await server.StandardInput.WriteLineAsync(line);
            string? reply = await server.StandardOutput.ReadLineAsync(timeout.Token);
            Assert.NotNull(reply);
            var response = JsonSerializer.Deserialize<JsonElement>(reply);
            Assert.Equal(id, response.GetProperty("id").GetString());
            return response;
        }

        try
        {
            var premature = await SendAsync("before", "tools/call", new { name = "nox.system.get_info" });
            Assert.Equal(-32002, premature.GetProperty("error").GetProperty("code").GetInt32());
            var init = await SendAsync("init", "initialize", new
            {
                protocolVersion = NoxConstants.McpProtocolVersion, capabilities = new { },
                clientInfo = new { name = "Nox.Test", version = "1" }
            });
            Assert.Equal(NoxConstants.AppVersion, init.GetProperty("result").GetProperty("serverInfo").GetProperty("version").GetString());
            var unconfirmed = await SendAsync("pending", "tools/list", new { });
            Assert.True(unconfirmed.TryGetProperty("error", out _));
            await server.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            var empty = await SendAsync("projects", "tools/call", new { name = "nox.project.list" });
            Assert.Equal("[]", empty.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString());
            var health = await SendAsync("resource", "resources/read", new { uri = "nox://status/health" });
            var entry = health.GetProperty("result").GetProperty("contents")[0];
            Assert.Equal("application/json", entry.GetProperty("mimeType").GetString());
            Assert.Contains("explorerActive", entry.GetProperty("text").GetString());
            var unknown = await SendAsync("unsupported", "resources/read", new { uri = "nox://other" });
            Assert.True(unknown.TryGetProperty("error", out _));
            server.StandardInput.Close();
            await server.WaitForExitAsync(timeout.Token);
            Assert.Equal(0, server.ExitCode);
        }
        finally
        {
            if (!server.HasExited) server.Kill();
        }
    }

    [Fact]
    public void SelfAnalysisReadsRealNoxRepositoryWithoutModifyingFiles()
    {
        string? repo = NoxPaths.FindSourceRoot();
        Assert.NotNull(repo);
        var proposals = NoxSelfAnalysisEngine.AnalyzeDetailed(repo);
        Assert.True(proposals.Count >= 3);
        Assert.Contains(proposals, p => p.TouchesProtectedSecurityBoundary);
        Assert.Throws<OperationCanceledException>(() => NoxSelfAnalysisEngine.AnalyzeDetailed(repo, new CancellationToken(true)));
    }
}
