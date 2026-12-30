using System.Text;
using Nox.Platform.Windows;
using Xunit;

namespace Nox.IntegrationTests;

public sealed class WindowsPlatformTests
{
    [Fact]
    public async Task HardwareMonitor_ReturnsRealSystemValues()
    {
        var monitor = new WindowsHardwareMonitor();
        await Task.Delay(150);
        var snap = await monitor.CaptureSnapshotAsync();

        Assert.True(snap.Memory.TotalBytes > 0);
        Assert.True(snap.Disks.Count >= 1);
        Assert.False(string.IsNullOrWhiteSpace(snap.Cpu.ProcessorName));
        Assert.False(string.IsNullOrWhiteSpace(snap.OsDescription));
        Assert.True(snap.NoxProcessWorkingSetBytes > 0);
    }

    [Fact]
    public async Task AppCatalog_DiscoversRealInstalledApps()
    {
        var catalog = new WindowsAppCatalog();
        var apps = await catalog.GetInstalledAppsAsync(forceRefresh: true);
        Assert.True(apps.Count >= 6);
        Assert.Contains(apps, a => a.DisplayName.Contains("Explorer", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CredentialStore_RoundTripsAndDeletesTestEntry()
    {
        var store = new WindowsCredentialStore();
        string key = $"Nox/IntegrationTest/{Guid.NewGuid():N}";
        string testValue = "nox-integration-check-value";

        try
        {
            await store.SaveSecretAsync(key, testValue);
            Assert.True(await store.HasSecretAsync(key));
            Assert.Equal(testValue, await store.GetSecretAsync(key));
        }
        finally
        {
            await store.DeleteSecretAsync(key);
        }

        Assert.False(await store.HasSecretAsync(key));
    }

    [Fact]
    public void DpapiProtector_RoundTripsBytes()
    {
        var protector = new WindowsDpapiProtector();
        byte[] plain = Encoding.UTF8.GetBytes("Nox DPAPI Test Payload");
        byte[] cipher = protector.Protect(plain);
        Assert.NotEqual(plain, cipher);
        Assert.Equal(plain, protector.Unprotect(cipher));
    }

    [Fact]
    public void AudioAndNetworkServices_ReturnValidSnapshots()
    {
        var audio = new WindowsAudioControl().GetState();
        Assert.InRange(audio.VolumePercent, 0, 100);
        Assert.False(string.IsNullOrWhiteSpace(audio.StatusMessage));

        var net = new WindowsNetworkStatus().GetState();
        Assert.False(string.IsNullOrWhiteSpace(net.StatusMessage));
    }

    [Fact]
    public void AutostartService_IsReadableAndDisabledByDefault()
    {
        var autostart = new WindowsAutostartService();
        Assert.False(autostart.IsEnabled());
    }

    [Fact]
    public void ProcessMonitorPowerSchemesAndDisplayInfoReturnRealData()
    {
        var procs = new WindowsProcessMonitor().GetRunningProcesses(10);
        Assert.True(procs.Count >= 1);

        var schemes = new WindowsPowerSchemeService().GetAvailableSchemes();
        Assert.True(schemes.Count >= 1);
        Assert.Contains(schemes, s => s.IsActive);

        var disp = new WindowsDisplayInfoService().GetDisplayInfo();
        Assert.True(disp.MonitorCount >= 1);
        Assert.True(disp.PrimaryWidthPx > 0);
        Assert.True(disp.ScaleFactorPercent >= 100);
    }
}
