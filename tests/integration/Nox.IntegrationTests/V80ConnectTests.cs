using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using Nox.Connect;
using Nox.Contracts.Platform;
using Nox.Platform.Windows;
using Nox.Security;
using Xunit;

namespace Nox.IntegrationTests;

public sealed class V80ConnectTests : IDisposable
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly Clock _clock = new();
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("nox-connect-test-");
    private readonly string _keyPrefix = "Nox.Test." + Guid.NewGuid().ToString("N");
    private readonly InMemoryAuditSink _audit = new();
    private bool _networkAllowed = true;

    private NoxConnectChannel Channel(string name) =>
        new(Path.Combine(_dir.FullName, name + ".bin"), new WindowsDpapiProtector(),
            new PermissionBroker(_audit), () => WindowsDeviceIdentity.OpenCertificate(_keyPrefix + name),
            () => _networkAllowed, _clock);

    private static ConnectAddress Start(NoxConnectChannel channel, int port = 0) =>
        channel.Start(IPAddress.Loopback, confirmed: true, port);

    [Fact]
    public async Task MutuallyAuthenticatedHandoffRequiresConsentAndSurvivesRestartUntilRevoked()
    {
        using var sender = Channel("A");
        using var receiver = Channel("B");
        var a = Start(sender);
        var b = Start(receiver);
        Assert.NotEqual(a.PublicKeyId, b.PublicKeyId);
        string code = receiver.BeginPairing(true);
        await sender.PairAsync(b.ToString(), code, true);
        Assert.Equal(TimeSpan.Zero, receiver.PairingRemaining);
        var paired = Assert.Single(await receiver.ListPairedDevicesAsync());
        Assert.Equal(a.PublicKeyId, paired.DeviceId);
        Assert.Equal(NoxDeviceTrustState.PairedRestricted, paired.TrustState);
        Assert.Empty(paired.AllowedCapabilities);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sender.PairAsync(b.ToString(), code, true));
        await sender.TestAsync(b.PublicKeyId, true);
        await receiver.TestAsync(a.PublicKeyId, true);

        const string text = "Beispiel für die Übergabe\nAufgabe 42";
        TextHandoff? received = null;
        receiver.Received += h => received = h;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sender.SendTextAsync(b.PublicKeyId, text, true));
        Assert.Null(received);
        Assert.Throws<UnauthorizedAccessException>(() => receiver.AllowIncomingText(a.PublicKeyId, true, false));
        receiver.AllowIncomingText(a.PublicKeyId, true, true);
        Assert.Throws<ArgumentException>(() => { _ = sender.SendTextAsync(b.PublicKeyId, "password=example", true); });
        Assert.Throws<ArgumentException>(() => { _ = sender.SendTextAsync(b.PublicKeyId, new string('a', 2001), true); });
        Assert.Null(received);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sender.SendTextAsync(b.PublicKeyId, text, false));
        await sender.SendTextAsync(b.PublicKeyId, text, true);
        Assert.Equal(text, received?.Text);
        Assert.Equal(a.PublicKeyId, received?.DeviceId);
        Assert.DoesNotContain(_audit.GetRecent(), e => e.Detail.Contains(text, StringComparison.Ordinal) || e.Detail.Contains(code, StringComparison.Ordinal));
        var state = File.ReadAllBytes(Path.Combine(_dir.FullName, "B.bin"));
        string metadata = Encoding.UTF8.GetString(new WindowsDpapiProtector().Unprotect(state));
        Assert.DoesNotContain(a.PublicKeyId, Encoding.UTF8.GetString(state));
        Assert.DoesNotContain(text, metadata);
        Assert.DoesNotContain(code, metadata);
        receiver.Dispose();

        using var restarted = Channel("B");
        Assert.Equal(b.PublicKeyId, Start(restarted, b.Port).PublicKeyId);
        Assert.Equal(NoxDeviceTrustState.PairedApproved, Assert.Single(await restarted.ListPairedDevicesAsync()).TrustState);
        await sender.SendTextAsync(b.PublicKeyId, text, true);
        restarted.AllowIncomingText(a.PublicKeyId, false, true);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sender.SendTextAsync(b.PublicKeyId, text, true));
        await restarted.RevokeDeviceAsync(a.PublicKeyId);
        Assert.Empty(await restarted.ListPairedDevicesAsync());
        await AssertRejectedAsync(() => sender.TestAsync(b.PublicKeyId, true));
        using var reopened = Channel("B");
        Assert.Empty(await reopened.ListPairedDevicesAsync());
    }

    [Fact]
    public async Task InvitationBindsServerKeyAndExpiresOrLocksAfterThreeWrongCodes()
    {
        using var a = Channel("A");
        using var b = Channel("B");
        Start(a);
        var remote = Start(b);
        string code = b.BeginPairing(true);
        var wrongIdentity = remote with { PublicKeyId = new string('A', 64) };
        await AssertRejectedAsync(() => a.PairAsync(wrongIdentity.ToString(), code, true));
        Assert.Empty(await b.ListPairedDevicesAsync());
        string bad = code == "12345678" ? "87654321" : "12345678";
        for (int i = 0; i < 3; i++)
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => a.PairAsync(remote.ToString(), bad, true));
        Assert.Equal(TimeSpan.Zero, b.PairingRemaining);
        await AssertRejectedAsync(() => a.PairAsync(remote.ToString(), code, true));
        code = b.BeginPairing(true);
        _clock.Now = _clock.Now.AddMinutes(2);
        await AssertRejectedAsync(() => a.PairAsync(remote.ToString(), code, true));
        Assert.Empty(await a.ListPairedDevicesAsync());
        Assert.Empty(await b.ListPairedDevicesAsync());
    }

    [Fact]
    public async Task OfflineAndStopBlockRequestsAndDoNotCreateBackgroundConnections()
    {
        using var a = Channel("A");
        Assert.Null(a.LocalAddress);
        Assert.Throws<UnauthorizedAccessException>(() => a.Start(IPAddress.Loopback, false, 0));
        Assert.Throws<ArgumentException>(() => a.Start(IPAddress.Any, true));
        _networkAllowed = false;
        Assert.Throws<InvalidOperationException>(() => Start(a));
        Assert.False(CngKey.Exists(_keyPrefix + "A"));
        _networkAllowed = true;
        var address = Start(a);
        a.BeginPairing(true);
        a.Stop();
        Assert.Null(a.LocalAddress);
        Assert.Equal(TimeSpan.Zero, a.PairingRemaining);
        await Assert.ThrowsAsync<InvalidOperationException>(() => a.TestAsync("test", true));
        using var socket = new TcpClient();
        await Assert.ThrowsAsync<SocketException>(() => socket.ConnectAsync(address.Address, address.Port));
    }

    [Fact]
    public void CorruptRegistryPreventsStartupWithoutReplacingTheFile()
    {
        string path = Path.Combine(_dir.FullName, "A.bin");
        byte[] damaged = [1, 2, 3];
        File.WriteAllBytes(path, damaged);
        using var a = Channel("A");
        Assert.ThrowsAny<CryptographicException>(() => Start(a));
        Assert.False(CngKey.Exists(_keyPrefix + "A"));
        Assert.Null(a.LocalAddress);
        Assert.Equal(damaged, File.ReadAllBytes(path));
    }

    private static async Task AssertRejectedAsync(Func<Task> action)
    {
        Exception? error = await Record.ExceptionAsync(action);
        Assert.True(error is IOException or AuthenticationException or SocketException or UnauthorizedAccessException,
            error?.ToString() ?? "Die Verbindung wurde unerwartet akzeptiert.");
    }

    public void Dispose()
    {
        foreach (string key in new[] { _keyPrefix + "A", _keyPrefix + "B" })
        {
            if (!CngKey.Exists(key)) continue;
            using var testKey = CngKey.Open(key);
            testKey.Delete();
        }
        _dir.Delete(recursive: true);
    }
}
