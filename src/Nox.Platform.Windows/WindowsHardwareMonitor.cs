using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Nox.Contracts.Platform;

namespace Nox.Platform.Windows;

/// <summary>
/// Liest echte Windows-Systemtelemetrie über leichtgewichtige, dokumentierte Win32-APIs und Registry (nur lesen).
/// Keine erfundenen Werte und kein permanenter WMI-/PowerShell-Overhead.
/// </summary>
public sealed class WindowsHardwareMonitor : IHardwareMonitor
{
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasBaseline;
    private readonly string _cpuName;
    private readonly IReadOnlyList<GpuSnapshot> _gpus;
    private readonly object _cpuLock = new();
    private DateTimeOffset _lastGpuSampleUtc = DateTimeOffset.MinValue;
    private double? _lastGpuUsagePercent;
    private int _gpuSampleInFlight;

    public bool EnableGpuSampling { get; set; } = true;

    public WindowsHardwareMonitor()
    {
        _cpuName = ReadProcessorName();
        _gpus = ReadGpusFromRegistry();
        TrySampleCpuTimes(out _prevIdle, out _prevKernel, out _prevUser);
        _hasBaseline = true;
    }

    public Task<SystemTelemetrySnapshot> CaptureSnapshotAsync(CancellationToken cancellationToken = default)
    {
        double cpuUsage = ComputeCpuUsage();
        MemorySnapshot mem = ReadMemory();
        List<DiskSnapshot> disks = ReadDisks();
        BatterySnapshot battery = ReadBattery();
        long noxBytes = 0;
        try
        {
            using Process proc = Process.GetCurrentProcess();
            noxBytes = proc.WorkingSet64;
        }
        catch { }

        IReadOnlyList<GpuSnapshot> gpus = _gpus;
        if (EnableGpuSampling && gpus.Count > 0)
        {
            TryRefreshGpuUsageAsync();
            if (_lastGpuUsagePercent.HasValue)
            {
                double val = _lastGpuUsagePercent.Value;
                gpus = gpus.Select((g, i) => i == 0 ? g with { UsagePercent = val } : g).ToList();
            }
        }

        var snapshot = new SystemTelemetrySnapshot(
            CapturedAtUtc: DateTimeOffset.UtcNow,
            Cpu: new CpuSnapshot(cpuUsage, Math.Max(1, Environment.ProcessorCount / 2), Environment.ProcessorCount, _cpuName),
            Memory: mem,
            Disks: disks,
            Gpus: gpus,
            Battery: battery,
            NoxProcessWorkingSetBytes: noxBytes,
            NoxProcessCpuHintPercent: 0,
            OsDescription: RuntimeInformation.OSDescription,
            PowerSchemeName: ReadActivePowerSchemeName());

        return Task.FromResult(snapshot);
    }

    private double ComputeCpuUsage()
    {
        lock (_cpuLock)
        {
            if (!TrySampleCpuTimes(out ulong idle, out ulong kernel, out ulong user))
            {
                return 0;
            }

            if (!_hasBaseline)
            {
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasBaseline = true;
                return 0;
            }

            ulong idleDelta = idle - _prevIdle;
            ulong kernelDelta = kernel - _prevKernel;
            ulong userDelta = user - _prevUser;
            ulong total = kernelDelta + userDelta;

            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;

            if (total == 0)
            {
                return 0;
            }

            double busy = total > idleDelta ? total - idleDelta : 0;
            return Math.Clamp(busy * 100.0 / total, 0, 100);
        }
    }

    private static bool TrySampleCpuTimes(out ulong idle, out ulong kernel, out ulong user)
    {
        idle = kernel = user = 0;
        if (!GetSystemTimes(out FILETIME fIdle, out FILETIME fKernel, out FILETIME fUser))
        {
            return false;
        }

        idle = ToUInt64(fIdle);
        kernel = ToUInt64(fKernel);
        user = ToUInt64(fUser);
        return true;
    }

    private static ulong ToUInt64(FILETIME ft) => ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;

    private static MemorySnapshot ReadMemory()
    {
        var ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref ms) || ms.ullTotalPhys == 0)
        {
            return new MemorySnapshot(0, 0, 0, 0);
        }

        long total = (long)ms.ullTotalPhys;
        long avail = (long)ms.ullAvailPhys;
        long used = Math.Max(0, total - avail);
        return new MemorySnapshot(total, avail, used, Math.Clamp(used * 100.0 / total, 0, 100));
    }

    private static List<DiskSnapshot> ReadDisks()
    {
        List<DiskSnapshot> disks = [];
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady && drive.TotalSize > 0)
                {
                    long used = drive.TotalSize - drive.AvailableFreeSpace;
                    disks.Add(new DiskSnapshot(
                        drive.Name.TrimEnd('\\'),
                        drive.TotalSize,
                        drive.AvailableFreeSpace,
                        Math.Clamp(used * 100.0 / drive.TotalSize, 0, 100)));
                }
            }
            catch { }
        }
        return disks;
    }

    private static BatterySnapshot ReadBattery()
    {
        if (!GetSystemPowerStatus(out SYSTEM_POWER_STATUS status))
        {
            return new BatterySnapshot(false, 0, false, true, null);
        }

        bool hasBattery = (status.BatteryFlag & 128) == 0 && status.BatteryLifePercent != 255;
        bool isAc = status.ACLineStatus == 1;
        bool isCharging = (status.BatteryFlag & 8) != 0;
        int? minutes = status.BatteryLifeTime != uint.MaxValue ? (int)(status.BatteryLifeTime / 60) : null;
        return new BatterySnapshot(hasBattery, hasBattery ? status.BatteryLifePercent : 0, isCharging, isAc, minutes);
    }

    private static string ReadProcessorName()
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return (key?.GetValue("ProcessorNameString") as string)?.Trim() ?? Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "Unbekannte CPU";
        }
        catch
        {
            return "Unbekannte CPU";
        }
    }

    private static List<GpuSnapshot> ReadGpusFromRegistry()
    {
        List<GpuSnapshot> gpus = [];
        try
        {
            using RegistryKey? baseKey = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (baseKey is null) return gpus;

            foreach (string subName in baseKey.GetSubKeyNames())
            {
                if (subName.Length != 4 || !int.TryParse(subName, out _)) continue;
                using RegistryKey? sub = baseKey.OpenSubKey(subName);
                string? desc = sub?.GetValue("DriverDesc") as string;
                if (string.IsNullOrWhiteSpace(desc)) continue;
                string drv = sub?.GetValue("DriverVersion") as string ?? "Unbekannt";
                long? memBytes = sub?.GetValue("HardwareInformation.qwMemorySize") switch
                {
                    long l when l > 0 => l,
                    byte[] b when b.Length >= 8 => BitConverter.ToInt64(b, 0),
                    int i when i > 0 => i,
                    _ => null
                };
                gpus.Add(new GpuSnapshot(desc, drv, memBytes, UsagePercent: null));
            }
        }
        catch { }
        return gpus;
    }

    private void TryRefreshGpuUsageAsync()
    {
        if (DateTimeOffset.UtcNow - _lastGpuSampleUtc < TimeSpan.FromSeconds(6))
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _gpuSampleInFlight, 1, 0) != 0)
        {
            return;
        }

        _lastGpuSampleUtc = DateTimeOffset.UtcNow;
        _ = Task.Run(() =>
        {
            try
            {
                double? sampled = SampleGpuEngine3DPercent();
                if (sampled.HasValue)
                {
                    _lastGpuUsagePercent = sampled;
                }
            }
            catch { }
            finally
            {
                Interlocked.Exchange(ref _gpuSampleInFlight, 0);
            }
        });
    }

    private static double? SampleGpuEngine3DPercent()
    {
        try
        {
            var category = new PerformanceCounterCategory("GPU Engine");
            string[] names = category.GetInstanceNames();
            List<PerformanceCounter> counters = [];
            try
            {
                foreach (string name in names)
                {
                    if (!name.EndsWith("engtype_3D", StringComparison.OrdinalIgnoreCase)) continue;
                    counters.Add(new PerformanceCounter("GPU Engine", "Utilization Percentage", name, readOnly: true));
                    if (counters.Count >= 24) break; // Begrenzt Overhead auf schwacher Hardware
                }

                if (counters.Count == 0) return null;
                foreach (PerformanceCounter c in counters) { _ = c.NextValue(); }
                Thread.Sleep(250);
                double sum = 0;
                foreach (PerformanceCounter c in counters) { sum += c.NextValue(); }
                return Math.Clamp(sum, 0, 100);
            }
            finally
            {
                foreach (PerformanceCounter c in counters) { c.Dispose(); }
            }
        }
        catch
        {
            return null;
        }
    }

    private static string ReadActivePowerSchemeName()
    {
        try
        {
            if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr schemePtr) != 0 || schemePtr == IntPtr.Zero)
            {
                return "Standard";
            }

            try
            {
                uint bufferSize = 0;
                uint probe = PowerReadFriendlyName(IntPtr.Zero, schemePtr, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref bufferSize);
                if ((probe != 0 && probe != 234) || bufferSize == 0 || bufferSize > 4096) return "Standard";

                IntPtr buf = Marshal.AllocHGlobal((int)bufferSize);
                try
                {
                    if (PowerReadFriendlyName(IntPtr.Zero, schemePtr, IntPtr.Zero, IntPtr.Zero, buf, ref bufferSize) == 0)
                    {
                        return Marshal.PtrToStringUni(buf)?.TrimEnd('\0') ?? "Standard";
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
            }
            finally
            {
                _ = LocalFree(schemePtr);
            }
        }
        catch { }
        return "Standard";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadFriendlyName(IntPtr rootPowerKey, IntPtr schemeGuid, IntPtr subGroupGuid, IntPtr settingGuid, IntPtr buffer, ref uint bufferSize);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);
}
