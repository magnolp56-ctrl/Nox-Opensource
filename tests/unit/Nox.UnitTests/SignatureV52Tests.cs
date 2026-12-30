using Nox.Contracts;
using Nox.Contracts.Sdk;
using Nox.Core;
using Xunit;

namespace Nox.UnitTests;

public sealed class SignatureV52Tests
{
    [Fact]
    public void SignatureDesignTokensUseCanonicalV52Palette()
    {
        Assert.Equal("#08090C", NoxDesignTokens.ObsidianHex);
        Assert.Equal("#14171D", NoxDesignTokens.GraphiteHex);
        Assert.Equal("#20242C", NoxDesignTokens.CarbonHex);
        Assert.Equal("#8993A3", NoxDesignTokens.TitaniumHex);
        Assert.Equal("#C4CBD6", NoxDesignTokens.SilverHex);
        Assert.Equal("#EAF4FF", NoxDesignTokens.IceHex);
        Assert.Equal("#438CFF", NoxDesignTokens.ElectricBlueHex);
        Assert.Equal("#6DDCFF", NoxDesignTokens.CyanHex);
        Assert.Equal("#8B75FF", NoxDesignTokens.VioletHex);
        Assert.Equal(NoxDesignTokens.ObsidianHex, NoxDesignTokens.DarkPalette.DeepBlack);
    }

    [Fact]
    public void SearchEngineSupportsFuzzyAndBilingualMatching()
    {
        Assert.True(NoxSearchEngine.Score("einstellungen", "Nox Settings", "", NoxSearchEngine.GetBilingualKeywords("settings")) > 0);
        Assert.True(NoxSearchEngine.Score("dateien", "Nox Explorer", "", NoxSearchEngine.GetBilingualKeywords("explorer")) > 0);
        Assert.True(NoxSearchEngine.Score("trm", "Nox Terminal") > 0);
        Assert.Equal(0, NoxSearchEngine.Score("zzzzqqqq", "Nox Terminal"));
        Assert.True(NoxSearchEngine.Score("Nox Settings", "Nox Settings") > NoxSearchEngine.Score("nst", "Nox Settings"));
    }

    [Fact]
    public void ShortcutRegistryExportImportPreservesEmergencyExit()
    {
        List<NoxShortcutBinding> original = NoxShortcutRegistry.GetProfileBindings(NoxShortcutProfile.NoxProductivity);
        string json = NoxShortcutRegistry.ExportBindingsJson(original);
        IReadOnlyList<NoxShortcutBinding> imported = NoxShortcutRegistry.ImportBindingsJson(json);
        Assert.Equal(original.Count, imported.Count);
        Assert.Contains(imported, b => b.CommandId == "emergency_exit" && b.IsReservedOsProtected);

        // Selbst wenn JSON den Notfall-Eintrag entfernt, stellt Import ihn automatisch wieder her
        string stripped = NoxShortcutRegistry.ExportBindingsJson(original.Where(b => b.CommandId != "emergency_exit").ToList());
        IReadOnlyList<NoxShortcutBinding> restored = NoxShortcutRegistry.ImportBindingsJson(stripped);
        Assert.Contains(restored, b => b.CommandId == "emergency_exit" && b.IsReservedOsProtected);
    }
}
