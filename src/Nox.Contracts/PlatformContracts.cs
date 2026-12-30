namespace Nox.Contracts.Platform;

public sealed record CpuSnapshot(
    double UsagePercent,
    int PhysicalCores,
    int LogicalProcessors,
    string ProcessorName);

public sealed record MemorySnapshot(
    long TotalBytes,
    long AvailableBytes,
    long UsedBytes,
    double UsagePercent);

public sealed record DiskSnapshot(
    string DriveName,
    long TotalBytes,
    long FreeBytes,
    double UsagePercent);

public sealed record GpuSnapshot(
    string Name,
    string DriverVersion,
    long? DedicatedOrSharedBytes,
    double? UsagePercent);

public sealed record BatterySnapshot(
    bool HasBattery,
    int ChargePercent,
    bool IsCharging,
    bool IsOnAcPower,
    int? EstimatedMinutesRemaining);

public sealed record SystemTelemetrySnapshot(
    DateTimeOffset CapturedAtUtc,
    CpuSnapshot Cpu,
    MemorySnapshot Memory,
    IReadOnlyList<DiskSnapshot> Disks,
    IReadOnlyList<GpuSnapshot> Gpus,
    BatterySnapshot Battery,
    long NoxProcessWorkingSetBytes,
    double NoxProcessCpuHintPercent,
    string OsDescription,
    string PowerSchemeName);

public sealed record AudioDeviceInfo(
    string Id,
    string Name,
    bool IsDefault);

public sealed record AudioStateSnapshot(
    bool IsSupported,
    int VolumePercent,
    bool IsMuted,
    IReadOnlyList<AudioDeviceInfo> OutputDevices,
    string StatusMessage);

public sealed record NetworkStateSnapshot(
    bool IsConnected,
    bool HasWifi,
    string ConnectionType,
    string AdapterName,
    string? SsidOrNetworkName,
    string LinkSpeedText,
    string StatusMessage);

public sealed record InstalledAppEntry(
    string Id,
    string DisplayName,
    string LaunchTarget,
    string? Arguments,
    string Source,
    string? Category = null,
    string? Publisher = null);

public sealed record RunningProcessInfo(
    int ProcessId,
    string ProcessName,
    string? WindowTitle,
    long WorkingSetBytes,
    double? TotalProcessorSeconds);

public sealed record PowerSchemeInfo(
    Guid SchemeGuid,
    string Name,
    bool IsActive);

public sealed record DisplayInfo(
    int MonitorCount,
    int PrimaryWidthPx,
    int PrimaryHeightPx,
    uint SystemDpi,
    double ScaleFactorPercent);

public sealed record BrightnessSnapshot(
    bool IsSupported,
    int LevelPercent,
    string StatusMessage);

public interface IBrightnessService
{
    BrightnessSnapshot GetBrightness();
    bool TrySetBrightness(int levelPercent, out string errorMessage);
}

public interface IHardwareMonitor
{
    Task<SystemTelemetrySnapshot> CaptureSnapshotAsync(CancellationToken cancellationToken = default);
}

public interface IProcessMonitor
{
    IReadOnlyList<RunningProcessInfo> GetRunningProcesses(int maxCount = 60);
    IReadOnlyList<RunningProcessInfo> FindByProcessNames(IEnumerable<string> processNames);
}

public interface IPowerSchemeService
{
    IReadOnlyList<PowerSchemeInfo> GetAvailableSchemes();
    bool TrySetActiveScheme(Guid schemeGuid, out string errorMessage);
}

public interface IDisplayInfoService
{
    DisplayInfo GetDisplayInfo();
}

public interface IAppCatalogService
{
    Task<IReadOnlyList<InstalledAppEntry>> GetInstalledAppsAsync(bool forceRefresh = false, CancellationToken cancellationToken = default);
}

public interface IAudioControlService
{
    AudioStateSnapshot GetState();
    bool TrySetVolume(int volumePercent);
    bool TrySetMuted(bool muted);
}

public interface INetworkStatusService
{
    NetworkStateSnapshot GetState();
}

public interface IProcessLauncher
{
    bool TryLaunchApp(InstalledAppEntry app, out string errorMessage);
    bool TryOpenWindowsSettings(string msSettingsUri, out string errorMessage);
    bool TryRevealPath(string path, out string errorMessage);
    bool TryOpenExplorerTaskbarOrFolder(out string errorMessage);
}

public interface IAutostartService
{
    bool IsEnabled();
    bool TrySetEnabled(bool enabled, string executablePath, out string errorMessage);
}
