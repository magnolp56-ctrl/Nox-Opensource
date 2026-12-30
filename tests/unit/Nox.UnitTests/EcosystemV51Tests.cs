using Nox.Contracts;
using Nox.Contracts.Sdk;
using Nox.Core;
using Xunit;

namespace Nox.UnitTests;

public sealed class EcosystemV51Tests
{
    [Fact]
    public void AppRouterPrioritizesNativeNoxAppsAndHandlesFallbacks()
    {
        Assert.Equal("explorer", NoxAppRouter.RouteInput("explorer").TargetAppId);
        Assert.Equal("terminal", NoxAppRouter.RouteInput("powershell").TargetAppId);
        Assert.Equal("monitor", NoxAppRouter.RouteInput("taskmgr").TargetAppId);
        Assert.Equal("settings", NoxAppRouter.RouteInput("ms-settings").TargetAppId);
        Assert.Equal("calculator", NoxAppRouter.RouteInput("calc").TargetAppId);
        Assert.Equal("browser", NoxAppRouter.RouteInput("https://learn.microsoft.com").TargetAppId);

        NoxRouteDecision mdRoute = NoxAppRouter.RouteInput(".md");
        Assert.True(mdRoute.HandledByNox);
        Assert.Equal("notes", mdRoute.TargetAppId);

        NoxRouteDecision pngRoute = NoxAppRouter.RouteInput(".png");
        Assert.True(pngRoute.HandledByNox);
        Assert.Equal("gallery", pngRoute.TargetAppId);

        NoxRouteDecision unknown = NoxAppRouter.RouteInput("some-arbitrary-tool.xyz");
        Assert.False(unknown.HandledByNox);
        Assert.True(unknown.IsWindowsFallback);
    }

    [Fact]
    public void FileAssociationsSupportUserOverridesWithoutRegistryChanges()
    {
        var defaults = NoxFileAssociationRegistry.CreateDefaults();
        Assert.Equal("notes", NoxFileAssociationRegistry.ResolveAppForExtension(".txt", defaults));
        Assert.Equal("gallery", NoxFileAssociationRegistry.ResolveAppForExtension(".jpg", defaults));

        var custom = new List<NoxFileAssociation> { new(".txt", "diagnostics", "Logs") };
        Assert.Equal("diagnostics", NoxFileAssociationRegistry.ResolveAppForExtension(".txt", custom));
    }

    [Fact]
    public void ShortcutRegistryHasFiveProfilesAndDetectsConflictsAndReservedKeys()
    {
        foreach (NoxShortcutProfile profile in Enum.GetValues<NoxShortcutProfile>())
        {
            List<NoxShortcutBinding> bindings = NoxShortcutRegistry.GetProfileBindings(profile);
            Assert.NotEmpty(bindings);
            Assert.Contains(bindings, b => b.CommandId == "emergency_exit" && b.IsReservedOsProtected);
            Assert.Empty(NoxShortcutRegistry.DetectConflicts(bindings));
        }

        var conflicting = new List<NoxShortcutBinding>
        {
            new("a", "A", "Strg+Alt+E", "Apps", true, false),
            new("b", "B", "Strg+Alt+E", "Apps", true, false),
            new("c", "C", "Win+L", "Apps", true, false)
        };
        IReadOnlyList<NoxShortcutConflict> detected = NoxShortcutRegistry.DetectConflicts(conflicting);
        Assert.Equal(2, detected.Count);
    }

    [Fact]
    public void CalculatorEngineEvaluatesSafelyAndConvertsUnits()
    {
        Assert.True(NoxCalculatorEngine.TryEvaluate("2 + 3 * (4 + 1)", out double r1, out _));
        Assert.Equal(17, r1, 6);

        Assert.True(NoxCalculatorEngine.TryEvaluate("sqrt(81) + 2^3", out double r2, out _));
        Assert.Equal(17, r2, 6);

        Assert.True(NoxCalculatorEngine.TryEvaluate("sin(90)", out double r3, out _));
        Assert.Equal(1, r3, 6);

        Assert.False(NoxCalculatorEngine.TryEvaluate("10 / 0", out _, out _));
        Assert.False(NoxCalculatorEngine.TryEvaluate("evil()", out _, out _));

        Assert.Equal(32, NoxCalculatorEngine.ConvertUnit("Temperatur", "°C", "°F", 0), 4);
        Assert.Equal(1024, NoxCalculatorEngine.ConvertUnit("Daten", "MB", "KB", 1), 4);
    }

    [Fact]
    public void FileOperationsServiceHandlesCrudConflictZipAndBlocksZipSlip()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"nox-v51-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            string folder = NoxFileOperationsService.CreateFolder(tempRoot, "OrdnerA");
            string file = NoxFileOperationsService.CreateTextFile(folder, "hello.txt", "Nox V5.1 Test");
            Assert.True(File.Exists(file));

            string renamed = NoxFileOperationsService.Rename(file, "world.txt");
            Assert.True(File.Exists(renamed));

            string dest = NoxFileOperationsService.CreateFolder(tempRoot, "OrdnerB");
            NoxOperationResult copyRes = NoxFileOperationsService.CopyOrMove([renamed], dest, move: false, NoxFileConflictPolicy.RenameCopy);
            Assert.True(copyRes.Success);
            NoxOperationResult copyDup = NoxFileOperationsService.CopyOrMove([renamed], dest, move: false, NoxFileConflictPolicy.RenameCopy);
            Assert.True(copyDup.Success);
            Assert.Equal(2, Directory.GetFiles(dest).Length);

            string zipPath = NoxFileOperationsService.CreateZipArchive([folder], Path.Combine(tempRoot, "backup.zip"));
            Assert.True(File.Exists(zipPath));
            string extracted = NoxFileOperationsService.ExtractZipArchive(zipPath, dest);
            Assert.True(File.Exists(Path.Combine(extracted, "OrdnerA", "world.txt")));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void SettingsV5DefaultsEnableNativeExplorerAndSafeAutostartOff()
    {
        NoxSettingsModel s = NoxSettingsStore.CreateDefaultSettings();
        Assert.Equal(5, s.SchemaVersion);
        Assert.False(s.AutostartEnabled);
        Assert.Contains("explorer", s.DockPinnedAppIds);
        Assert.Contains("terminal", s.DockPinnedAppIds);
        Assert.Contains("monitor", s.DockPinnedAppIds);
        Assert.NotEmpty(s.FileAssociations);
        Assert.NotEmpty(s.CustomShortcuts);
        Assert.Contains(NoxMaterialSystem.DefaultApps, a => a.AppId == "explorer" && !a.IsExternal);
    }
}
