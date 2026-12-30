using Nox.Contracts;
using Nox.Contracts.Events;
using Nox.Contracts.Platform;
using Nox.Contracts.Sdk;

namespace Nox.Gaming;

public sealed record GameSessionSnapshot(
    GameProfile Profile,
    int ProcessId,
    DateTimeOffset StartedAtUtc,
    double BaselineCpuPercent,
    double BaselineRamPercent,
    double? BaselineGpuPercent,
    bool GamingModeApplied);

public sealed record SavedPreGamingVisualState(
    NoxVisualMode VisualMode,
    NoxPerformanceProfile PerformanceProfile,
    bool ReducedMotion);

/// <summary>
/// Erkennt konfigurierte Spiele (z. B. Roblox) anhand realer Prozessnamen.
/// Keine DLL-Injection, keine Anti-Cheat-Manipulation, keine erfundenen FPS-Werte.
/// </summary>
public sealed class GamingMonitorService
{
    private readonly IProcessMonitor _processMonitor;
    private readonly IHardwareMonitor _hardwareMonitor;
    private readonly INoxEventBus? _eventBus;
    private readonly HashSet<string> _ignoredThisRun = new(StringComparer.OrdinalIgnoreCase);

    public GameSessionSnapshot? ActiveSession { get; private set; }
    public SavedPreGamingVisualState? SavedState { get; private set; }
    public bool IsGamingModeActive => SavedState is not null;

    public event Action<GameProfile, RunningProcessInfo>? GameDetected;
    public event Action<GameSessionSnapshot>? GameExited;

    public GamingMonitorService(
        IProcessMonitor processMonitor,
        IHardwareMonitor hardwareMonitor,
        INoxEventBus? eventBus = null)
    {
        _processMonitor = processMonitor ?? throw new ArgumentNullException(nameof(processMonitor));
        _hardwareMonitor = hardwareMonitor ?? throw new ArgumentNullException(nameof(hardwareMonitor));
        _eventBus = eventBus;
    }

    public async Task<GameSessionSnapshot?> PollAsync(
        IReadOnlyList<GameProfile> profiles,
        CancellationToken cancellationToken = default)
    {
        List<GameProfile> enabled = profiles.Where(p => p.Enabled && !string.IsNullOrWhiteSpace(p.ProcessName)).ToList();
        if (enabled.Count == 0)
        {
            ClearExitedIfNeeded(null);
            return ActiveSession;
        }

        IReadOnlyList<RunningProcessInfo> found = _processMonitor.FindByProcessNames(enabled.Select(p => p.ProcessName));
        if (found.Count == 0)
        {
            ClearExitedIfNeeded(null);
            return null;
        }

        RunningProcessInfo matchProc = found[0];
        GameProfile? matchProfile = enabled.FirstOrDefault(p =>
            string.Equals(NormalizeName(p.ProcessName), NormalizeName(matchProc.ProcessName), StringComparison.OrdinalIgnoreCase));
        if (matchProfile is null)
        {
            return ActiveSession;
        }

        if (ActiveSession is not null && ActiveSession.ProcessId == matchProc.ProcessId)
        {
            return ActiveSession;
        }

        SystemTelemetrySnapshot baseline = await _hardwareMonitor.CaptureSnapshotAsync(cancellationToken).ConfigureAwait(false);
        double? gpu = baseline.Gpus.Count > 0 ? baseline.Gpus[0].UsagePercent : null;

        ActiveSession = new GameSessionSnapshot(
            Profile: matchProfile,
            ProcessId: matchProc.ProcessId,
            StartedAtUtc: DateTimeOffset.UtcNow,
            BaselineCpuPercent: baseline.Cpu.UsagePercent,
            BaselineRamPercent: baseline.Memory.UsagePercent,
            BaselineGpuPercent: gpu,
            GamingModeApplied: IsGamingModeActive);

        if (!_ignoredThisRun.Contains(matchProfile.Id))
        {
            _eventBus?.Publish(new NoxEvent("gaming.detected", "Nox.Gaming", matchProfile.DisplayName));
            GameDetected?.Invoke(matchProfile, matchProc);
        }

        return ActiveSession;
    }

    public void IgnoreProfileForCurrentSession(string profileId) =>
        _ignoredThisRun.Add(profileId);

    public NoxSettingsModel ActivateGamingMode(NoxSettingsModel currentSettings)
    {
        if (SavedState is null)
        {
            SavedState = new SavedPreGamingVisualState(
                currentSettings.VisualMode,
                currentSettings.PerformanceProfile,
                currentSettings.ReducedMotion);
        }

        if (ActiveSession is not null)
        {
            ActiveSession = ActiveSession with { GamingModeApplied = true };
        }

        _eventBus?.Publish(new NoxEvent("gaming.mode_enabled", "Nox.Gaming", ActiveSession?.Profile.DisplayName ?? "Manuell"));

        return currentSettings with
        {
            PerformanceProfile = NoxPerformanceProfile.Gaming,
            VisualMode = NoxVisualMode.Performance,
            ReducedMotion = true
        };
    }

    public NoxSettingsModel DeactivateGamingMode(NoxSettingsModel currentSettings)
    {
        if (SavedState is null)
        {
            return currentSettings;
        }

        SavedPreGamingVisualState restore = SavedState;
        SavedState = null;

        if (ActiveSession is not null)
        {
            ActiveSession = ActiveSession with { GamingModeApplied = false };
        }

        _eventBus?.Publish(new NoxEvent("gaming.mode_disabled", "Nox.Gaming", "Einstellungen wiederhergestellt"));

        return currentSettings with
        {
            VisualMode = restore.VisualMode,
            PerformanceProfile = restore.PerformanceProfile,
            ReducedMotion = restore.ReducedMotion
        };
    }

    private void ClearExitedIfNeeded(GameSessionSnapshot? _)
    {
        if (ActiveSession is not null)
        {
            GameSessionSnapshot ended = ActiveSession;
            ActiveSession = null;
            _eventBus?.Publish(new NoxEvent("gaming.exited", "Nox.Gaming", ended.Profile.DisplayName));
            GameExited?.Invoke(ended);
        }
    }

    private static string NormalizeName(string name) =>
        name.Trim().EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? name.Trim()[..^4]
            : name.Trim();
}
