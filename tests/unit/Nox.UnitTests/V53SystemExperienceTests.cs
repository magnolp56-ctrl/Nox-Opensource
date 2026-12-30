using Nox.Contracts.Sdk;
using Nox.Core;
using Xunit;

namespace Nox.UnitTests;

public sealed class V53SystemExperienceTests
{
    [Fact]
    public void WinKeyTapStateMachineHandlesSoloTapAndProtectsChordsAndGaming()
    {
        var sm = new WinKeyTapStateMachine();

        // 1. Solo Win tap when Nox is foreground & Gaming OFF -> toggles & masks
        sm.OnWinKeyDown(featureEnabled: true, isNoxForegroundOrStartOpen: true, isGamingModeActive: false);
        WinKeyEvaluation solo = sm.OnWinKeyUp(featureEnabled: true, isNoxForegroundOrStartOpen: true, isGamingModeActive: false);
        Assert.True(solo.ShouldToggleStartMenu);
        Assert.True(solo.ShouldMaskWindowsStartMenu);

        // 2. Win + L chord -> NEVER masks or toggles Start Menu
        sm.OnWinKeyDown(true, true, false);
        sm.OnOtherKeyActivity();
        WinKeyEvaluation chord = sm.OnWinKeyUp(true, true, false);
        Assert.False(chord.ShouldToggleStartMenu);
        Assert.False(chord.ShouldMaskWindowsStartMenu);

        // 3. Key repeat while holding Win -> does not break single tap
        sm.OnWinKeyDown(true, true, false);
        sm.OnWinKeyDown(true, true, false);
        WinKeyEvaluation repeat = sm.OnWinKeyUp(true, true, false);
        Assert.True(repeat.ShouldToggleStartMenu);

        // 4. Gaming mode active -> NEVER intercepts
        sm.OnWinKeyDown(true, true, isGamingModeActive: true);
        Assert.False(sm.OnWinKeyUp(true, true, true).ShouldToggleStartMenu);

        // 5. External app foreground (Chrome/VS Code) -> NEVER intercepts
        sm.OnWinKeyDown(true, isNoxForegroundOrStartOpen: false, isGamingModeActive: false);
        Assert.False(sm.OnWinKeyUp(true, false, false).ShouldToggleStartMenu);

        // 6. Feature disabled -> NEVER intercepts
        sm.OnWinKeyDown(featureEnabled: false, true, false);
        Assert.False(sm.OnWinKeyUp(false, true, false).ShouldToggleStartMenu);
    }

    [Fact]
    public void ModeCenterCombinesModesAndRespectsAutomationHysteresis()
    {
        NoxSettingsModel baseSet = NoxSettingsStore.CreateDefaultSettings() with
        {
            NightModeEnabled = true,
            FocusModeEnabled = true,
            AutoModeBatterySaver = true,
            BatterySaverThresholdPercent = 25,
            AutoModeNightSchedule = true,
            NightModeStartHour = 21,
            NightModeEndHour = 6
        };

        string summary = NoxModeCenter.GetActiveModesSummary(baseSet, isGamingActive: true);
        Assert.Contains("Night", summary, StringComparison.Ordinal);
        Assert.Contains("Focus", summary, StringComparison.Ordinal);
        Assert.Contains("Gaming", summary, StringComparison.Ordinal);

        // Low battery triggers Battery Saver
        NoxModeEvaluation low = NoxModeCenter.EvaluateRules(baseSet, currentHour: 22, hasBattery: true, batteryPercent: 20, isOnAcPower: false, false, false);
        Assert.True(low.SuggestBatterySaver);
        Assert.False(low.SuggestNightRestore);

        // Hysterese: bei 28 % (zwischen 25 % und 32 %) wird NICHT sofort zurückgeschaltet!
        NoxSettingsModel saving = baseSet with { BatterySaverModeEnabled = true };
        NoxModeEvaluation mid = NoxModeCenter.EvaluateRules(saving, currentHour: 22, hasBattery: true, batteryPercent: 28, isOnAcPower: false, false, false);
        Assert.False(mid.SuggestBatteryRestore);

        // Erst >= 32 % oder am Netzteil wird wiederhergestellt
        NoxModeEvaluation high = NoxModeCenter.EvaluateRules(saving, currentHour: 22, hasBattery: true, batteryPercent: 34, isOnAcPower: false, false, false);
        Assert.True(high.SuggestBatteryRestore);

        // Manuelle Übersteuerung blockiert automatische Umschaltung
        NoxModeEvaluation overridden = NoxModeCenter.EvaluateRules(baseSet, currentHour: 12, hasBattery: true, batteryPercent: 15, isOnAcPower: false, manualBatteryOverride: true, manualNightOverride: true);
        Assert.False(overridden.SuggestBatterySaver);
        Assert.False(overridden.SuggestNightRestore);

        // Nachtfenster über Mitternacht
        Assert.True(NoxModeCenter.IsInNightWindow(23, 21, 6));
        Assert.True(NoxModeCenter.IsInNightWindow(3, 21, 6));
        Assert.False(NoxModeCenter.IsInNightWindow(14, 21, 6));
    }
}
