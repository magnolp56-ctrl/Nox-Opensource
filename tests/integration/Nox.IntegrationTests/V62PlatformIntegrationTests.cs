using Nox.Contracts;
using Nox.Contracts.Agents;
using Nox.Platform.Windows;
using Nox.Security;
using Xunit;

namespace Nox.IntegrationTests;

public sealed class V62PlatformIntegrationTests
{
    [Fact]
    public async Task SafeCodeExecutionGuardBlocksTraversalCommandsAndReadsRealGitStatus()
    {
        string root = Path.GetTempPath();
        Assert.True(SafeCodeExecutionGuard.IsPathInsideAuthorizedRoot(Path.Combine(root, "sub", "a.cs"), root, out _));
        Assert.False(SafeCodeExecutionGuard.IsPathInsideAuthorizedRoot(Path.Combine(root, "..", "Windows", "System32"), root, out _));

        Assert.False(SafeCodeExecutionGuard.IsCommandSafeToPreview("rm -rf /", out _));
        Assert.False(SafeCodeExecutionGuard.IsCommandSafeToPreview("Set-MpPreference -DisableRealtimeMonitoring $true", out _));
        Assert.True(SafeCodeExecutionGuard.IsCommandSafeToPreview("dotnet test Nox.sln", out _));

        string? repo = Nox.Core.NoxPaths.FindSourceRoot();
        Assert.NotNull(repo);
        if (Path.Exists(Path.Combine(repo, ".git")))
        {
            var (ok, output) = await SafeCodeExecutionGuard.RunGitReadOnlyAsync(repo, ["status", "--short", "--branch"]);
            Assert.True(ok);
            Assert.StartsWith("## ", output);
        }
    }

    [Fact]
    public async Task McpStdioClientCompletesRealLocalHandshakeAndEnforcesPermissions()
    {
        // Minimaler lokaler PowerShell-StdIO-MCP-Echo-Testserver (JSON-RPC 2.0, kein Netzwerk!)
        string script = """
            while ($null -ne ($line = [Console]::In.ReadLine())) {
                $req = $line | ConvertFrom-Json
                if ($req.method -eq 'initialize') {
                    [Console]::Out.WriteLine('{"jsonrpc":"2.0","id":' + $req.id + ',"result":{"protocolVersion":"2025-03-26","capabilities":{"tools":{}}}}')
                    [Console]::Out.Flush()
                } elseif ($req.method -eq 'tools/list') {
                    [Console]::Out.WriteLine('{"jsonrpc":"2.0","id":' + $req.id + ',"result":{"tools":[{"name":"echo_test","description":"Test tool","inputSchema":{}}]}}')
                    [Console]::Out.Flush()
                } elseif ($req.method -eq 'resources/list') {
                    [Console]::Out.WriteLine('{"jsonrpc":"2.0","id":' + $req.id + ',"result":{"resources":[]}}')
                    [Console]::Out.Flush()
                } elseif ($req.method -eq 'tools/call') {
                    [Console]::Out.WriteLine('{"jsonrpc":"2.0","id":' + $req.id + ',"result":{"content":[{"type":"text","text":"MCP_OK"}]}}')
                    [Console]::Out.Flush()
                }
            }
            """;
        string tmp = Path.Combine(Path.GetTempPath(), $"nox-mcp-test-{Guid.NewGuid():N}.ps1");
        await File.WriteAllTextAsync(tmp, script);
        try
        {
            var broker = new PermissionBroker(new InMemoryAuditSink());
            var cfg = new NoxMcpServerConfig("test-local", "Test Echo", "stdio", "powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -File \"{tmp}\"", Enabled: true, IsLocalStdio: true,
                PermissionLevel.Level2AuthorizedFileOrApp, TimeoutSeconds: 15);
            using var client = new McpStdioClient(cfg, broker);

            var (ok, msg) = await client.ConnectAndDiscoverAsync();
            Assert.True(ok, msg);
            Assert.Single(client.DiscoveredTools);
            Assert.Equal("echo_test", client.DiscoveredTools[0].ToolName);

            // Mit Level1Ceiling MUSS der MCP-Tool-Aufruf blockiert werden!
            var (deniedOk, _) = await client.CallToolAsync("echo_test", "{}", PermissionLevel.Level1SafeLocal);
            Assert.False(deniedOk);

            // Mit Level2Ceiling + Bestätigung wird er ausgeführt und gewrappt!
            var (callOk, callOut) = await client.CallToolAsync("echo_test", "{}", PermissionLevel.Level2AuthorizedFileOrApp, userConfirmed: true);
            Assert.True(callOk, callOut);
            Assert.Contains("MCP_OK", callOut);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    private sealed class InMemoryAuditSink : Nox.Contracts.Security.IAuditSink
    {
        public void Record(Nox.Contracts.Security.AuditEntry entry) { }
        public IReadOnlyList<Nox.Contracts.Security.AuditEntry> GetRecent(int maxCount = 100) => [];
    }
}
