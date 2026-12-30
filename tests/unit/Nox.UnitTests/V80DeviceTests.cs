using Nox.Connect;
using Nox.Contracts;
using Nox.Core;
using Xunit;

namespace Nox.UnitTests;

public sealed class V80DeviceTests
{
    private static readonly string Key = new('B', 64);

    [Fact]
    public void QrContainsOnlyThePublicInvitationAndRejectsUnreadableInput()
    {
        var local = ConnectAddress.Parse($"NOX1 192.168.10.1:47681 {Key}");
        byte[] image = ConnectQr.Render(local);
        Assert.Equal(local, ConnectQr.Read(image, ConnectQr.Size, ConnectQr.Size));
        Array.Clear(image);
        Assert.Throws<FormatException>(() => ConnectQr.Read(image, ConnectQr.Size, ConnectQr.Size));
        Assert.Throws<FormatException>(() => ConnectQr.Read(image, int.MaxValue, int.MaxValue));
    }

    [Theory]
    [InlineData("10.0.0.10")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.2")]
    [InlineData("192.168.178.2")]
    public void InvitationRoundTripsOnlyThePublicEndpoint(string address)
    {
        string invitation = $"NOX1 {address}:47681 {Key}";
        var parsed = ConnectAddress.Parse(invitation);
        Assert.Equal(invitation, parsed.ToString());
        Assert.Equal(ConnectAddress.DefaultPort, parsed.Port);
        Assert.Throws<FormatException>(() => ConnectAddress.Parse(invitation + " 00000000"));
        Assert.Throws<FormatException>(() => ConnectAddress.Parse(invitation[..^1]));
        Assert.Throws<FormatException>(() => ConnectAddress.Parse(invitation[..^1] + "z"));
    }

    [Theory]
    [InlineData("0.0.0.0:47681")]
    [InlineData("172.32.0.1:47681")]
    [InlineData("172.15.0.1:47681")]
    [InlineData("169.254.0.1:47681")]
    [InlineData("192.168.1.1:443")]
    [InlineData("192.168.1.1:67676")]
    [InlineData("192.168.1.1:47682")]
    [InlineData("10.1:47681")]
    [InlineData("10.0.0.1")]
    [InlineData("example.invalid:47681")]
    [InlineData("[::1]:47681")]
    [InlineData("https://192.168.1.1:47681")]
    public void InvalidEndpointsAreRejectedBeforeOpeningAnySocket(string endpoint)
    {
        Assert.Throws<FormatException>(() => ConnectAddress.Parse($"NOX1 {endpoint} {Key}"));
    }

    [Theory]
    [InlineData("connect")]
    [InlineData("Geräte")]
    [InlineData("geraete")]
    [InlineData("devices")]
    public void DeviceSearchOpensTheLocalDeviceCenter(string command)
    {
        var route = NoxAppRouter.RouteInput(command);
        Assert.True(route.HandledByNox);
        var app = Assert.Single(NoxMaterialSystem.DefaultApps, a => a.AppId == route.TargetAppId);
        Assert.Equal(NoxViewKind.Devices, app.ViewKind);
    }
}
