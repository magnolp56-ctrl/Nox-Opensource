using Nox.Platform.Windows;
using Xunit;

namespace Nox.IntegrationTests;

public sealed class HardeningPlatformTests
{
    [Fact]
    public void McpStdioClient_SplitsArgumentsWithEscapedQuotes()
    {
        var args = McpStdioClient.SplitCommandLineArguments("--repo=\"C:\\Program Files\\My Repo\" --note=\"say \\\"hi\\\"\"");
        Assert.Equal(2, args.Count);
        Assert.Equal("--repo=C:\\Program Files\\My Repo", args[0]);
        Assert.Equal("--note=say \"hi\"", args[1]);
    }

    [Fact]
    public void SafeCodeExecutionGuard_BlocksTraversalAndNullByte()
    {
        string root = Path.Combine(Path.GetTempPath(), $"nox-safe-root-{Guid.NewGuid():N}");
        Assert.False(SafeCodeExecutionGuard.IsPathInsideAuthorizedRoot(Path.Combine(root, "..", "escape.txt"), root, out _));
        Assert.False(SafeCodeExecutionGuard.IsPathInsideAuthorizedRoot(root + "\0bad", root, out _));
    }
}
