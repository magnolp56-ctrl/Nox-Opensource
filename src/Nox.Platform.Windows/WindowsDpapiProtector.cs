using System.Security.Cryptography;
using Nox.Contracts.Security;

namespace Nox.Platform.Windows;

/// <summary>
/// Lokale Datenverschlüsselung über Windows DPAPI (CurrentUser).
/// </summary>
public sealed class WindowsDpapiProtector : ISecretProtector
{
    private static readonly byte[] Entropy = "Nox.LocalMemory.v1"u8.ToArray();

    public bool IsAvailable => OperatingSystem.IsWindows();

    public byte[] Protect(byte[] plaintext) =>
        ProtectedData.Protect(plaintext, Entropy, DataProtectionScope.CurrentUser);

    public byte[] Unprotect(byte[] ciphertext) =>
        ProtectedData.Unprotect(ciphertext, Entropy, DataProtectionScope.CurrentUser);
}
