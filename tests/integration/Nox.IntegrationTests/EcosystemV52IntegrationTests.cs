using System.Text;
using Nox.Platform.Windows;
using Xunit;

namespace Nox.IntegrationTests;

public sealed class EcosystemV52IntegrationTests
{
    [Fact]
    public async Task TerminalSessionExecutesPowerShellAndCleansUp()
    {
        IReadOnlyList<NoxShellProfile> profiles = WindowsTerminalSession.DiscoverInstalledProfiles();
        Assert.NotEmpty(profiles);
        NoxShellProfile ps = profiles.First(p => p.Id == "powershell");

        var sb = new StringBuilder();
        var hit = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var session = new WindowsTerminalSession(ps);
        session.OutputReceived += chunk =>
        {
            lock (sb) sb.Append(chunk);
            if (chunk.Contains("NOX_V52_OK", StringComparison.Ordinal)) hit.TrySetResult(true);
        };
        session.Start();
        await session.SendCommandAsync("Write-Output 'NOX_V52_OK'");

        Task completed = await Task.WhenAny(hit.Task, Task.Delay(TimeSpan.FromSeconds(10)));
        session.Kill();

        Assert.Same(hit.Task, completed);
        Assert.Contains("NOX_V52_OK", sb.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NetworkDiagnosticsAndProcessSafetyAndBrightnessAreHonest()
    {
        IReadOnlyList<NetworkAdapterDetail> adapters = WindowsNetworkDiagnostics.GetAdapters();
        Assert.NotEmpty(adapters);

        Assert.True(WindowsProcessSafetyService.IsProtectedProcess("explorer", 1234));
        Assert.True(WindowsProcessSafetyService.IsProtectedProcess("lsass", 600));
        Assert.True(WindowsProcessSafetyService.IsProtectedProcess("Nox", Environment.ProcessId));
        Assert.False(WindowsProcessSafetyService.TryTerminateProcess(1234, "explorer", out _));
        Assert.False(WindowsProcessSafetyService.IsProtectedProcess("notepad", 99999));

        var br = new WindowsBrightnessService().GetBrightness();
        Assert.NotNull(br.StatusMessage);
        if (br.IsSupported)
        {
            Assert.InRange(br.LevelPercent, 0, 100);
        }
    }
}
