using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Nox.Contracts;
using Nox.Contracts.Platform;
using Nox.Contracts.Security;
using Nox.Security;

namespace Nox.Connect;

public sealed record TextHandoff(string DeviceId, string Text, DateTimeOffset ReceivedUtc);

/// <summary>Eine aktive Netzwerkschnittstelle pro Nox-Instanz. Eine Anfrage pro TLS-Verbindung.</summary>
public sealed class NoxConnectChannel : INoxDeviceSyncChannel, IDisposable
{
    private readonly Lock _gate = new();
    private readonly IPermissionBroker _permissions;
    private readonly DeviceRegistry _registry;
    private readonly Func<X509Certificate2> _identity;
    private readonly Func<bool> _enabled;
    private readonly TimeProvider _clock;
    private X509Certificate2? _certificate;
    private TcpListener? _listener;
    private CancellationTokenSource? _lifetime;
    private CancellationTokenSource? _outgoing;
    private string? _code;
    private DateTimeOffset _expires;
    private int _attempts;
    private bool _disposed;

    public NoxConnectChannel(string registryFile, ISecretProtector protector, IPermissionBroker permissions,
        Func<X509Certificate2> identity, Func<bool> networkAllowed, TimeProvider? clock = null)
    {
        _permissions = permissions;
        _registry = new DeviceRegistry(registryFile, protector);
        _identity = identity;
        _enabled = networkAllowed;
        _clock = clock ?? TimeProvider.System;
    }

    public string ChannelId => "nox.connect.lan.v1";
    public bool IsEncrypted => true;
    public bool IsLocalNetworkOnly => true;
    public ConnectAddress? LocalAddress { get; private set; }
    public event Action? Changed;
    public event Action<TextHandoff>? Received;

    public TimeSpan PairingRemaining
    {
        get
        {
            lock (_gate)
            {
                var left = _expires - _clock.GetUtcNow();
                if (left > TimeSpan.Zero && _code is not null) return left;
                _code = null;
                return TimeSpan.Zero;
            }
        }
    }

    public Task<IReadOnlyList<NoxPairedDeviceDescriptor>> ListPairedDevicesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate) return Task.FromResult<IReadOnlyList<NoxPairedDeviceDescriptor>>(_registry.List());
    }

    private void CheckPermission(string action, bool confirmed)
    {
        var request = new PermissionRequest("connect." + action, "Nox Connect · " + action,
            PermissionLevel.Level3ConfirmableSystemChange, "Nox.DeviceCenter");
        if (!_permissions.Evaluate(request, PermissionLevel.Level2AuthorizedFileOrApp, confirmed).IsAllowed)
            throw new UnauthorizedAccessException("Diese Aktion benötigt deine Bestätigung.");
    }

    public ConnectAddress Start(IPAddress address, bool confirmed, int port = ConnectAddress.DefaultPort)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_enabled()) throw new InvalidOperationException("Im aktuellen Modus sind Geräteverbindungen gesperrt.");
            if (_listener is not null) throw new InvalidOperationException("Nox Connect ist bereits aktiv.");
            if (!ConnectAddress.IsLocal(address) || (!IPAddress.IsLoopback(address) && port != ConnectAddress.DefaultPort))
                throw new ArgumentException("Bitte eine private IPv4-Adresse wählen.");
            CheckPermission("start", confirmed);
            _ = _registry.List();
            _certificate ??= _identity();
            var id = ConnectTransport.KeyId(_certificate);
            var listener = new TcpListener(address, port) { ExclusiveAddressUse = true };
            try { listener.Start(4); }
            catch { listener.Stop(); throw; }
            _listener = listener;
            _lifetime = new CancellationTokenSource();
            LocalAddress = new ConnectAddress(address, ((IPEndPoint)listener.LocalEndpoint).Port, id);
            _ = ListenAsync(listener, _certificate, _lifetime.Token);
            return LocalAddress;
        }
    }

    public string BeginPairing(bool confirmed)
    {
        lock (_gate)
        {
            RequireActive();
            CheckPermission("invite", confirmed);
            _attempts = 0;
            _expires = _clock.GetUtcNow().AddMinutes(2);
            _code = RandomNumberGenerator.GetInt32(100_000_000).ToString("D8", System.Globalization.CultureInfo.InvariantCulture);
            return _code;
        }
    }

    public void CancelPairing()
    {
        lock (_gate) _code = null;
    }

    public void AllowIncomingText(string id, bool allow, bool confirmed)
    {
        lock (_gate)
        {
            CheckPermission(allow ? "allow-receive" : "deny-receive", confirmed);
            var peer = RequirePeer(id);
            try { _registry.Save(peer with { ReceiveText = allow }); }
            catch { Stop(); throw; }
        }
        Changed?.Invoke();
    }

    public Task RevokeDeviceAsync(string deviceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _code = null;
            _outgoing?.Cancel();
            try { _registry.Revoke(deviceId); }
            catch { Stop(); throw; }
        }
        Changed?.Invoke();
        return Task.CompletedTask;
    }

    private ConnectAddress RequireActive()
    {
        if (!_enabled() || LocalAddress is null || _lifetime is not { IsCancellationRequested: false })
            throw new InvalidOperationException("Nox Connect ist ausgeschaltet.");
        return LocalAddress;
    }

    private Peer RequirePeer(string id) =>
        _registry.Find(id) ?? throw new InvalidOperationException("Dieses Gerät ist nicht gekoppelt.");

    private static bool ValidCode(string? code) => code is { Length: 8 } && code.All(char.IsAsciiDigit);

    private static bool ValidText(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= 2000 &&
        !text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) &&
        string.Equals(text, SecretRedactor.Redact(text), StringComparison.Ordinal);

    public Task PairAsync(string invitation, string code, bool confirmed, CancellationToken cancellationToken = default)
    {
        var target = ConnectAddress.Parse(invitation);
        if (!ValidCode(code)) throw new FormatException("Bitte den achtstelligen Einmalcode eingeben.");
        return ExchangeAsync(target.PublicKeyId, "pair", target, code, null, confirmed, cancellationToken);
    }

    public Task TestAsync(string id, bool confirmed, CancellationToken cancellationToken = default) =>
        ExchangeAsync(id, "ping", null, null, null, confirmed, cancellationToken);

    public Task SendTextAsync(string id, string text, bool confirmed, CancellationToken cancellationToken = default)
    {
        if (!ValidText(text)) throw new ArgumentException("Bitte nur Text ohne Zugangsdaten senden (maximal 2.000 Zeichen).");
        return ExchangeAsync(id, "text", null, null, text, confirmed, cancellationToken);
    }

    private async Task ExchangeAsync(string id, string operation, ConnectAddress? invitation, string? code,
        string? text, bool confirmed, CancellationToken cancellationToken)
    {
        ConnectAddress local, remote;
        X509Certificate2 certificate;
        CancellationTokenSource request;
        lock (_gate)
        {
            local = RequireActive();
            if (_outgoing is not null) throw new InvalidOperationException("Eine Anfrage läuft bereits.");
            remote = invitation ?? RequirePeer(id).Endpoint;
            if (invitation is not null && _registry.Find(id) is null && _registry.List().Length >= 64)
                throw new InvalidOperationException("Die Geräteliste ist voll.");
            if (remote.PublicKeyId == local.PublicKeyId || IPAddress.IsLoopback(local.Address) != IPAddress.IsLoopback(remote.Address) ||
                (!IPAddress.IsLoopback(remote.Address) && remote.Port != ConnectAddress.DefaultPort))
                throw new InvalidOperationException("Das Ziel ist für diese Verbindung nicht zulässig.");
            CheckPermission(operation, confirmed);
            certificate = _certificate!;
            request = CancellationTokenSource.CreateLinkedTokenSource(_lifetime!.Token, cancellationToken);
            _outgoing = request;
        }
        try
        {
            request.CancelAfter(TimeSpan.FromSeconds(12));
            var token = request.Token;
            using var client = new TcpClient(new IPEndPoint(local.Address, 0));
            await client.ConnectAsync(remote.Address, remote.Port, token).ConfigureAwait(false);
            using var ssl = new SslStream(client.GetStream());
            await ConnectTransport.AuthenticateOutgoingAsync(ssl, certificate, remote.PublicKeyId, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            await ConnectTransport.WriteAsync(ssl, new LinkRequest(1, operation, local.Port, code, text), token).ConfigureAwait(false);
            var reply = await ConnectTransport.ReadAsync<LinkReply>(ssl, token).ConfigureAwait(false);
            if (!reply.Accepted) throw new UnauthorizedAccessException("Das andere Gerät hat die Anfrage abgelehnt. Code oder Freigabe prüfen.");
            lock (_gate)
            {
                token.ThrowIfCancellationRequested();
                RequireActive();
                var peer = operation == "pair"
                    ? new Peer(id, remote.Address.ToString(), remote.Port, false, _clock.GetUtcNow())
                    : RequirePeer(id) with { Seen = _clock.GetUtcNow() };
                _registry.Save(peer);
            }
            Changed?.Invoke();
        }
        finally
        {
            lock (_gate) _outgoing = null;
            request.Dispose();
        }
    }

    private async Task ListenAsync(TcpListener listener, X509Certificate2 certificate, CancellationToken token)
    {
        using var concurrency = new SemaphoreSlim(4, 4);
        try
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient peer = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                if (!concurrency.Wait(0, CancellationToken.None))
                {
                    peer.Dispose();
                    await Task.Delay(50, token).ConfigureAwait(false);
                    continue;
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        using (peer)
                        {
                            var remote = (IPEndPoint)peer.Client.RemoteEndPoint!;
                            if (!ConnectAddress.IsLocal(remote.Address)) return;
                            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                            deadline.CancelAfter(TimeSpan.FromSeconds(8));
                            using var ssl = new SslStream(peer.GetStream());
                            var id = await ConnectTransport.AuthenticateIncomingAsync(ssl, certificate, AcceptIdentity, deadline.Token).ConfigureAwait(false);
                            var message = await ConnectTransport.ReadAsync<LinkRequest>(ssl, deadline.Token).ConfigureAwait(false);
                            bool accepted = HandleIncoming(id, remote.Address, message, deadline.Token);
                            await ConnectTransport.WriteAsync(ssl, new LinkReply(accepted), deadline.Token).ConfigureAwait(false);
                        }
                    }
                    catch (Exception ex) when (ex is AuthenticationException or SocketException or IOException or
                        JsonException or InvalidDataException or OperationCanceledException or CryptographicException or UnauthorizedAccessException or ObjectDisposedException)
                    {
                        // Defekte oder unbestätigte Verbindung verwerfen. Keine Nutzdaten protokollieren.
                    }
                    finally
                    {
                        try { concurrency.Release(); }
                        catch (ObjectDisposedException) { }
                    }
                }, CancellationToken.None);
            }
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException or ObjectDisposedException) { }
        finally
        {
            lock (_gate)
            {
                if (_listener == listener) Stop();
            }
        }
    }

    private bool AcceptIdentity(string id)
    {
        lock (_gate)
        {
            return _enabled() && LocalAddress is { } local && id != local.PublicKeyId &&
                (_registry.Find(id) is not null || PairingRemaining > TimeSpan.Zero);
        }
    }

    private bool HandleIncoming(string id, IPAddress source, LinkRequest message, CancellationToken token)
    {
        TextHandoff? handoff = null;
        lock (_gate)
        {
            token.ThrowIfCancellationRequested();
            if (!_enabled() || message.Version != 1 || LocalAddress is not { } local ||
                IPAddress.IsLoopback(source) != IPAddress.IsLoopback(local.Address)) return false;
            Peer? peer = _registry.Find(id);
            if (message.Operation == "pair")
            {
                if (PairingRemaining == TimeSpan.Zero || message.Text is not null ||
                    message.Port is < 1024 or > 65535 ||
                    (!IPAddress.IsLoopback(source) && message.Port != ConnectAddress.DefaultPort)) return false;
                if (!ValidCode(message.Code) || !CryptographicOperations.FixedTimeEquals(
                        Encoding.ASCII.GetBytes(_code!), Encoding.ASCII.GetBytes(message.Code!)))
                {
                    if (++_attempts >= 3) _code = null;
                    return false;
                }
                _code = null;
                if (peer is null && _registry.List().Length >= 64) return false;
                peer = new Peer(id, source.ToString(), message.Port, false, _clock.GetUtcNow());
            }
            else
            {
                if (peer is null || message.Code is not null) return false;
                if (message.Operation == "text" && peer.ReceiveText && ValidText(message.Text))
                    handoff = new TextHandoff(id, message.Text!, _clock.GetUtcNow());
                else if (message.Operation != "ping" || message.Text is not null) return false;
            }

            var check = new PermissionRequest("connect.incoming." + message.Operation,
                "Nox Connect · Eingang", PermissionLevel.Level0ReadInfo, "Nox.Connect", IsUntrustedOrigin: true);
            if (!_permissions.Evaluate(check, PermissionLevel.Level0ReadInfo).IsAllowed) return false;
            _registry.Save(peer with { Seen = _clock.GetUtcNow() });
        }
        if (handoff is not null && !token.IsCancellationRequested) Received?.Invoke(handoff);
        Changed?.Invoke();
        return true;
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_listener is null) return;
            var listener = _listener;
            _listener = null;
            LocalAddress = null;
            _code = null;
            _lifetime!.Cancel();
            listener.Stop();
            _lifetime.Dispose();
            _lifetime = null;
        }
        Changed?.Invoke();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            Stop();
            _certificate?.Dispose();
            _certificate = null;
        }
    }
}
