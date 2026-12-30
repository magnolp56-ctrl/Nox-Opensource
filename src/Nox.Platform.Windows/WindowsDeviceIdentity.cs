using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Nox.Platform.Windows;

/// <summary>Der benutzergebundene CNG-Schlüssel bleibt lokal. Nox installiert keine Vertrauensanker.</summary>
public static class WindowsDeviceIdentity
{
    public const string DefaultKeyName = "Nox.Connect.Device.v1";

    public static X509Certificate2 OpenCertificate(string keyName = DefaultKeyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyName);
        var provider = CngProvider.MicrosoftSoftwareKeyStorageProvider;
        using var key = CngKey.Exists(keyName, provider)
            ? CngKey.Open(keyName, provider)
            : CngKey.Create(CngAlgorithm.ECDsaP256, keyName, new CngKeyCreationParameters
            {
                Provider = provider,
                ExportPolicy = CngExportPolicies.None,
                KeyUsage = CngKeyUsages.Signing
            });
        using var signer = new ECDsaCng(key);
        var request = new CertificateRequest("CN=nox-connect", signer, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new("1.3.6.1.5.5.7.3.1"), new("1.3.6.1.5.5.7.3.2") }, true));
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("nox-connect");
        request.CertificateExtensions.Add(names.Build());
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return request.CreateSelfSigned(now.AddMinutes(-5), now.AddDays(30));
    }
}
