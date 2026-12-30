using Nox.Contracts;
using Nox.Contracts.Sdk;
using Nox.Core;
using Xunit;

namespace Nox.UnitTests;

public sealed class DesktopExperienceV4Tests
{
    [Fact]
    public void WindowStateManagerTracksZOrderMinimizeMaximizeAndSnap()
    {
        var mgr = new NoxWindowStateManager();
        var w1 = mgr.OpenOrFocus("home", 1000, 650, 1920, 1000);
        var w2 = mgr.OpenOrFocus("intelligence", 980, 640, 1920, 1000);

        Assert.Equal("intelligence", mgr.FocusedAppId);
        Assert.True(mgr.GetZIndex("intelligence") > mgr.GetZIndex("home"));

        mgr.Focus("home");
        Assert.Equal("home", mgr.FocusedAppId);
        Assert.True(mgr.GetZIndex("home") > mgr.GetZIndex("intelligence"));

        var left = mgr.ComputeSnapRect(NoxSnapZone.LeftHalf, 1920, 1000);
        var right = mgr.ComputeSnapRect(NoxSnapZone.RightHalf, 1920, 1000);
        Assert.True(left.X + left.Width <= right.X);

        mgr.SetMinimized("home", true);
        Assert.Equal("intelligence", mgr.FocusedAppId);

        var max = mgr.ToggleMaximize("intelligence", 1920, 1000);
        Assert.True(max.IsMaximized);

        mgr.Close("intelligence");
        Assert.False(mgr.IsOpen("intelligence"));
        Assert.NotNull(w1);
        Assert.NotNull(w2);
    }

    [Fact]
    public void MaterialSystemProvidesSixMaterialsSixProfilesAndValidatesWallpapers()
    {
        Assert.Equal(6, NoxMaterialSystem.Materials.Count);
        Assert.Equal(6, NoxMaterialSystem.DesignProfiles.Count);
        Assert.True(NoxMaterialSystem.Wallpapers.Count >= 6);

        var defaults = NoxSettingsStore.CreateDefaultSettings();
        var perf = NoxMaterialSystem.ApplyProfile(defaults, NoxDesignProfile.Performance);
        Assert.Equal(NoxMaterialVariant.Performance, perf.MaterialVariant);
        Assert.True(perf.ReducedMotion);
        Assert.False(perf.AnimatedWallpaper);
        Assert.Equal(NoxDesktopMode.Performance, perf.DesktopMode);

        var silver = NoxMaterialSystem.ApplyProfile(defaults, NoxDesignProfile.DarkSilver);
        Assert.Equal(NoxMaterialVariant.SilverGlass, silver.MaterialVariant);
        Assert.Equal("nox-silver", silver.WallpaperPreset);

        Assert.False(NoxMaterialSystem.IsAllowedCustomWallpaperFile("C:\\nonexistent\\evil.exe"));
    }

    [Fact]
    public void SettingsV4DefaultsKeepDesktopSereneAndAutostartOff()
    {
        var s = NoxSettingsStore.CreateDefaultSettings();
        Assert.True(s.SchemaVersion >= 4);
        Assert.False(s.AutostartEnabled);
        Assert.False(s.ShowSystemBarTelemetry);
        Assert.True(s.ShowDesktopIcons);
        Assert.True(s.ShowDesktopWidgets);
        Assert.True(s.DockPinnedAppIds.Count >= 8);
    }
}
