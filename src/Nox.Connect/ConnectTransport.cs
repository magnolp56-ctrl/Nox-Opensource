using System.Buffers.Binary;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nox.Connect;

internal sealed record LinkRequest(int Version, string Operation, int Port, string? Code, string? Text);
internal sealed record LinkReply(bool Accepted);

internal static class ConnectTransport
{
    private const int MaxFrame = 16 * 1024;
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive = false,
        AllowDuplicateProperties = false,
        MaxDepth = 4
    };

    // Der Fingerabdruck bleibt bei der Erneuerung des lokalen Zertifikats stabil.
    public static string KeyId(X509Certificate2 certificate) =>
        Convert.ToHexString(SHA256.HashData(certificate.PublicKey.ExportSubjectPublicKeyInfo()));

    private static bool CheckRemote(X509Certificate? remote, Func<string, bool> accept)
    {
        if (remote is not X509Certificate2 cert ||
            DateTime.UtcNow < cert.NotBefore.ToUniversalTime() || DateTime.UtcNow > cert.NotAfter.ToUniversalTime())
            return false;
        using var key = cert.GetECDsaPublicKey();
        return key is { KeySize: 256 } && accept(KeyId(cert));
    }

    private static X509ChainPolicy OfflinePolicy() => new()
    {
        DisableCertificateDownloads = true,
        RevocationMode = X509RevocationMode.NoCheck
    };

    public static async Task<string> AuthenticateIncomingAsync(SslStream stream, X509Certificate2 local,
        Func<string, bool> acceptsIdentity, CancellationToken token)
    {
        string? identity = null;
        await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
        {
            ServerCertificate = local, ClientCertificateRequired = true,
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            AllowTlsResume = false, AllowRenegotiation = false, CertificateChainPolicy = OfflinePolicy(),
            RemoteCertificateValidationCallback = (_, remote, _, _) =>
                CheckRemote(remote, id => acceptsIdentity(identity = id))
        }, token).ConfigureAwait(false);
        if (!stream.IsMutuallyAuthenticated || identity is null) throw new AuthenticationException();
        return identity;
    }

    public static async Task AuthenticateOutgoingAsync(SslStream stream, X509Certificate2 local,
        string expectedKeyId, CancellationToken token)
    {
        await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "nox-connect",
            ClientCertificates = new X509CertificateCollection { local },
            LocalCertificateSelectionCallback = (_, _, _, _, _) => local,
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            AllowTlsResume = false, AllowRenegotiation = false, CertificateChainPolicy = OfflinePolicy(),
            RemoteCertificateValidationCallback = (_, remote, _, _) =>
                CheckRemote(remote, id => string.Equals(id, expectedKeyId, StringComparison.Ordinal))
        }, token).ConfigureAwait(false);
        if (!stream.IsMutuallyAuthenticated) throw new AuthenticationException();
    }

    public static async Task WriteAsync<T>(SslStream stream, T message, CancellationToken token)
    {
        byte[] frame = JsonSerializer.SerializeToUtf8Bytes(message, Options);
        if (frame.Length > MaxFrame) throw new InvalidDataException("Nachricht zu groß.");
        byte[] size = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(size, frame.Length);
        await stream.WriteAsync(size, token).ConfigureAwait(false);
        await stream.WriteAsync(frame, token).ConfigureAwait(false);
    }

    public static async Task<T> ReadAsync<T>(SslStream stream, CancellationToken token)
    {
        byte[] size = new byte[4];
        await stream.ReadExactlyAsync(size, token).ConfigureAwait(false);
        int length = BinaryPrimitives.ReadInt32BigEndian(size);
        if (length is <= 0 or > MaxFrame) throw new InvalidDataException("Ungültige Nachrichtenlänge.");
        byte[] frame = new byte[length];
        await stream.ReadExactlyAsync(frame, token).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(frame, Options) ?? throw new InvalidDataException("Leere Nachricht.");
    }
}
