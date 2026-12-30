using Nox.Contracts;
using Nox.Contracts.Sdk;
using Nox.Core;
using Xunit;

namespace Nox.UnitTests;

public sealed class CoreTests
{
    [Fact]
    public async Task SettingsStore_DefaultsAreSafeAndRecoversFromBackup()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"nox-core-{Guid.NewGuid():N}");
        try
        {
            var paths = new NoxPaths(tempRoot);
            var store = new NoxSettingsStore(paths);

            NoxSettingsModel initial = await store.LoadAsync();
            Assert.False(initial.AutostartEnabled);
            Assert.Equal(NoxPrivacyMode.LocalFirst, initial.PrivacyMode);
            Assert.Equal(NoxNetworkMode.LocalNetwork, initial.NetworkMode);
            Assert.Equal("de-DE", initial.Language);
            Assert.True(initial.Providers.Count >= 7);

            NoxSettingsModel updated = initial with { VisualMode = NoxVisualMode.Minimal };
            await store.SaveAsync(updated);
            await store.SaveAsync(updated with { VisualMode = NoxVisualMode.Premium });

            // Korrupte Hauptdatei simulieren -> Backup (.bak) muss greifen
            await File.WriteAllTextAsync(paths.SettingsFilePath, "{broken-json");
            NoxSettingsModel recovered = await store.LoadAsync();
            Assert.Equal(NoxVisualMode.Minimal, recovered.VisualMode);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    [Fact]
    public void DesignTokens_RespectReducedMotionAndCanonicalPalette()
    {
        Assert.Equal("#08090C", NoxDesignTokens.DarkPalette.DeepBlack);
        Assert.Equal("#14171D", NoxDesignTokens.DarkPalette.Graphite);
        Assert.Equal("#438CFF", NoxDesignTokens.DarkPalette.IceBlue);
        Assert.Equal("#8B75FF", NoxDesignTokens.DarkPalette.VioletAccent);

        Assert.True(NoxDesignTokens.GetProfile(NoxVisualMode.Glass, reducedMotion: false).EnableAnimations);
        Assert.False(NoxDesignTokens.GetProfile(NoxVisualMode.Glass, reducedMotion: true).EnableAnimations);
        Assert.False(NoxDesignTokens.GetProfile(NoxVisualMode.Performance, reducedMotion: false).EnableGlassBackdrop);
    }

    [Fact]
    public void Localization_SupportsGermanAndEnglish()
    {
        Assert.Equal("Zurück zu Windows", NoxLocalization.Get("BackToWindows", "de-DE"));
        Assert.Equal("Return to Windows", NoxLocalization.Get("BackToWindows", "en-US"));
        Assert.Equal("Guten Morgen", NoxLocalization.GetGreeting(new DateTime(2026, 12, 25, 8, 0, 0), "de-DE"));
    }
}
