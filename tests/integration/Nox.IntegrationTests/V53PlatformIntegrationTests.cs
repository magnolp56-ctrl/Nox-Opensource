using Nox.Platform.Windows;
using Xunit;

namespace Nox.IntegrationTests;

public sealed class V53PlatformIntegrationTests
{
    [Fact]
    public void WindowsSystemStatusReturnsHonestReadOnlyMetadata()
    {
        WindowsUpdateSecuritySnapshot snap = WindowsSystemStatusService.GetSnapshot();
        Assert.False(string.IsNullOrWhiteSpace(snap.WindowsEdition));
        Assert.False(string.IsNullOrWhiteSpace(snap.BuildText));
        Assert.False(string.IsNullOrWhiteSpace(snap.DefenderStatus));
        Assert.False(string.IsNullOrWhiteSpace(snap.FirewallStatus));
    }

    [Fact]
    public void PowerActionsHibernateCapabilityQueryDoesNotThrow()
    {
        // Rein lesende Abfrage — triggert niemals Shutdown/Sleep/Lock!
        _ = WindowsPowerActionsService.IsHibernateSupported();
        Assert.True(true);
    }
}
