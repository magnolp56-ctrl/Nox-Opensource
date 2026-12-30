using System.IO.Compression;
using Nox.Contracts;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Sdk;
using Nox.Core;
using Nox.Intelligence;
using Nox.Security;
using Xunit;

namespace Nox.UnitTests;

public sealed class OpenSourceHardeningTests
{
    [Fact]
    public void SecretRedactor_RedactsGitHubAwsSlackAndPrivateKeys()
    {
        string raw = string.Join(" ",
            "ghp_1234567890abcdefghijklmnop",
            "AKIA1234567890ABCDEF",
            "xoxb-1234567890-abcdef",
            "-----BEGIN RSA PRIVATE KEY-----\nabc\n-----END RSA PRIVATE KEY-----");

        string redacted = SecretRedactor.Redact(raw);
        Assert.DoesNotContain("ghp_1234567890abcdefghijklmnop", redacted);
        Assert.DoesNotContain("AKIA1234567890ABCDEF", redacted);
        Assert.DoesNotContain("xoxb-1234567890-abcdef", redacted);
        Assert.DoesNotContain("BEGIN RSA PRIVATE KEY", redacted);
        Assert.Contains("[REDACTED_PRIVATE_KEY]", redacted);
    }

    [Fact]
    public void PathGuard_SanitizesReservedWindowsDeviceNames()
    {
        Assert.Equal("_CON", PathGuard.SanitizeFileName("CON"));
        Assert.Equal("_NUL.txt", PathGuard.SanitizeFileName("NUL.txt"));
        Assert.Equal("_COM1.log", PathGuard.SanitizeFileName("COM1.log"));
        Assert.Equal("normal.txt", PathGuard.SanitizeFileName("normal.txt"));
    }

    [Fact]
    public void InputValidator_BlocksUserInfoHostBypassAndDelimiters()
    {
        Assert.False(InputValidator.TryNormalizeBrowserNavigation("user:pass@example.com", "https://www.startpage.com/sp/search?query={query}", out _, out _));
        Assert.False(InputValidator.IsAllowedMsSettingsUri("ms-settings:sound;calc"));
        Assert.False(InputValidator.IsAllowedMsSettingsUri("ms-settings:sound|whoami"));
        Assert.True(InputValidator.IsAllowedMsSettingsUri("ms-settings:display"));
    }

    [Fact]
    public void HexColorNormalizationAndLiveBrandingWork()
    {
        Assert.True(NoxDesignTokens.TryNormalizeHexColor("#438cff", out string norm));
        Assert.Equal("#438CFF", norm);
        Assert.True(NoxDesignTokens.TryNormalizeHexColor("aabbccdd", out string norm8));
        Assert.Equal("#AABBCCDD", norm8);
        Assert.False(NoxDesignTokens.TryNormalizeHexColor("not-a-color", out _));
        Assert.False(NoxDesignTokens.TryNormalizeHexColor("#12345", out _));

        var settings = new NoxSettingsModel
        {
            BrandName = "Aurora",
            BrandTagline = "CUSTOM WORKSPACE",
            UserProfile = new NoxUserProfile(DisplayName: "Alex"),
            AccentColorHex = "#4FD1A5",
            SecondaryAccentHex = "#38BDF8"
        };

        var snap = NoxIdentityCore.BuildSnapshot(settings, new NoxCapabilityRegistry(), [], []);
        Assert.Equal("Aurora", snap.Name);
        Assert.Equal("Alex", snap.Owner);
        Assert.Contains("Aurora", NoxIdentityCore.BuildIdentitySystemBlock(snap));
    }

    [Fact]
    public async Task SettingsStore_NormalizesInvalidHexBrandingAndFontScale()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"nox-settings-test-{Guid.NewGuid():N}");
        try
        {
            var paths = new NoxPaths(tempRoot);
            using var store = new NoxSettingsStore(paths);
            await store.SaveAsync(new NoxSettingsModel
            {
                BrandName = "  CustomOS  ",
                BrandTagline = "   ",
                AccentColorHex = "INVALID",
                SecondaryAccentHex = "#123456",
                CustomBackgroundHex = "BAD",
                UiFontScale = 5.0,
                UserProfile = new NoxUserProfile(DisplayName: "")
            });

            NoxSettingsModel loaded = await store.LoadAsync();
            Assert.Equal("CustomOS", loaded.BrandName);
            Assert.Equal(NoxConstants.Tagline, loaded.BrandTagline);
            Assert.Equal(NoxDesignTokens.ElectricBlueHex, loaded.AccentColorHex);
            Assert.Equal("#123456", loaded.SecondaryAccentHex);
            Assert.Null(loaded.CustomBackgroundHex);
            Assert.Equal(1.35, loaded.UiFontScale);
            Assert.Equal(NoxConstants.OwnerDisplayName, loaded.UserProfile.DisplayName);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ExtractZipArchive_BlocksZipSlipAndUnixSymlinkEntries()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"nox-zip-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            string slipZip = Path.Combine(tempRoot, "slip.zip");
            using (var zip = ZipFile.Open(slipZip, ZipArchiveMode.Create))
            {
                var entry = zip.CreateEntry("../evil.txt");
                using var w = new StreamWriter(entry.Open());
                w.Write("bad");
            }
            Assert.Throws<InvalidDataException>(() => NoxFileOperationsService.ExtractZipArchive(slipZip, tempRoot));

            string symZip = Path.Combine(tempRoot, "sym.zip");
            using (var zip = ZipFile.Open(symZip, ZipArchiveMode.Create))
            {
                var entry = zip.CreateEntry("link.txt");
                entry.ExternalAttributes = unchecked((int)(0xA1FFu << 16));
                using var w = new StreamWriter(entry.Open());
                w.Write("/etc/passwd");
            }
            Assert.Throws<InvalidDataException>(() => NoxFileOperationsService.ExtractZipArchive(symZip, tempRoot));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }
}
