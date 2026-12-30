using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Nox.Platform.Windows;

/// <summary>
/// Offizielle Windows-Energieaktionen für das Nox Power Center.
/// Erzwingt niemals Datenverlust (kein /f, kein EWX_FORCE).
/// </summary>
public static class WindowsPowerActionsService
{
    private const uint WmSysCommand = 0x0112;
    private const int ScMonitorPower = 0xF170;
    private const int HwndBroadcast = 0xFFFF;

    public static bool IsHibernateSupported()
    {
        try
        {
            return GetPwrCapabilities(out SYSTEM_POWER_CAPABILITIES caps) && caps.HiberFilePresent;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryLockWorkstation(out string message)
    {
        try
        {
            bool ok = LockWorkStation();
            message = ok ? "Windows wird gesperrt." : "Sperren fehlgeschlagen.";
            return ok;
        }
        catch (Exception ex) { message = ex.Message; return false; }
    }

    public static bool TrySleep(out string message)
    {
        try
        {
            bool ok = SetSuspendState(hibernate: false, forceCritical: false, disableWakeEvent: false);
            message = ok ? "Energiesparmodus wird aktiviert." : "Energiesparmodus nicht verfügbar.";
            return ok;
        }
        catch (Exception ex) { message = ex.Message; return false; }
    }

    public static bool TryHibernate(out string message)
    {
        if (!IsHibernateSupported())
        {
            message = "Ruhezustand ist auf diesem Gerät nicht aktiviert.";
            return false;
        }

        try
        {
            bool ok = SetSuspendState(hibernate: true, forceCritical: false, disableWakeEvent: false);
            message = ok ? "Ruhezustand wird aktiviert." : "Ruhezustand fehlgeschlagen.";
            return ok;
        }
        catch (Exception ex) { message = ex.Message; return false; }
    }

    public static void TurnOffDisplay()
    {
        try
        {
            _ = SendMessageW(new IntPtr(HwndBroadcast), WmSysCommand, new IntPtr(ScMonitorPower), new IntPtr(2));
        }
        catch { }
    }

    public static bool TryLogOff(out string message) => RunShutdown("shutdown.exe", "/l", "Abmeldung gestartet.", out message);
    public static bool TryRestartGraceful(out string message) => RunShutdown("shutdown.exe", "/r /t 10 /c \"Nox Power Center: Regulärer Neustart\"", "Neustart in 10 s (abbrechbar mit shutdown /a).", out message);
    public static bool TryShutdownGraceful(out string message) => RunShutdown("shutdown.exe", "/s /t 10 /c \"Nox Power Center: Reguläres Herunterfahren\"", "Herunterfahren in 10 s (abbrechbar mit shutdown /a).", out message);
    public static bool TryAbortScheduledShutdown(out string message) => RunShutdown("shutdown.exe", "/a", "Geplantes Herunterfahren/Neustarten abgebrochen.", out message);

    private static bool RunShutdown(string exe, string args, string okMsg, out string message)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = exe, Arguments = args, CreateNoWindow = true, UseShellExecute = false });
            message = okMsg;
            return true;
        }
        catch (Exception ex)
        {
            message = ex.Message;
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_CAPABILITIES
    {
        [MarshalAs(UnmanagedType.U1)] public bool PowerButtonPresent;
        [MarshalAs(UnmanagedType.U1)] public bool SleepButtonPresent;
        [MarshalAs(UnmanagedType.U1)] public bool LidPresent;
        [MarshalAs(UnmanagedType.U1)] public bool SystemS1;
        [MarshalAs(UnmanagedType.U1)] public bool SystemS2;
        [MarshalAs(UnmanagedType.U1)] public bool SystemS3;
        [MarshalAs(UnmanagedType.U1)] public bool SystemS4;
        [MarshalAs(UnmanagedType.U1)] public bool SystemS5;
        [MarshalAs(UnmanagedType.U1)] public bool HiberFilePresent;
        [MarshalAs(UnmanagedType.U1)] public bool FullWake;
        [MarshalAs(UnmanagedType.U1)] public bool VideoDimPresent;
        [MarshalAs(UnmanagedType.U1)] public bool ApmPresent;
        [MarshalAs(UnmanagedType.U1)] public bool UpsPresent;
        [MarshalAs(UnmanagedType.U1)] public bool ThermalControl;
        [MarshalAs(UnmanagedType.U1)] public bool ProcessorThrottle;
        public byte ProcessorMinThrottle;
        public byte ProcessorMaxThrottle;
        [MarshalAs(UnmanagedType.U1)] public bool FastSystemS4;
        [MarshalAs(UnmanagedType.U1)] public bool Hiberboot;
        [MarshalAs(UnmanagedType.U1)] public bool WakeAlarmPresent;
        [MarshalAs(UnmanagedType.U1)] public bool AoAc;
        [MarshalAs(UnmanagedType.U1)] public bool DiskSpinDown;
        public byte HiberFileType;
        [MarshalAs(UnmanagedType.U1)] public bool AoAcConnectivitySupported;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public byte[] spare3;
        [MarshalAs(UnmanagedType.U1)] public bool SystemBatteriesPresent;
        [MarshalAs(UnmanagedType.U1)] public bool BatteriesAreShortTerm;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 36)] public byte[] BatteryScale;
        public int AcOnLineWake;
        public int SoftLidWake;
        public int RtcWake;
        public int MinDeviceWakeState;
        public int DefaultLowLatencyWake;
    }

    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool LockWorkStation();
    [DllImport("powrprof.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetSuspendState([MarshalAs(UnmanagedType.U1)] bool hibernate, [MarshalAs(UnmanagedType.U1)] bool forceCritical, [MarshalAs(UnmanagedType.U1)] bool disableWakeEvent);
    [DllImport("powrprof.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetPwrCapabilities(out SYSTEM_POWER_CAPABILITIES caps);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
