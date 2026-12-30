using System.Runtime.InteropServices;
using Nox.Contracts.Platform;

namespace Nox.Platform.Windows;

/// <summary>
/// Dokumentierte Energieprofil-Verwaltung über powrprof.dll (lesen + explizit bestätigtes Umschalten).
/// </summary>
public sealed class WindowsPowerSchemeService : IPowerSchemeService
{
    private const uint AccessScheme = 16;

    public IReadOnlyList<PowerSchemeInfo> GetAvailableSchemes()
    {
        List<PowerSchemeInfo> result = [];
        Guid activeGuid = Guid.Empty;

        try
        {
            if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr activePtr) == 0 && activePtr != IntPtr.Zero)
            {
                try
                {
                    activeGuid = Marshal.PtrToStructure<Guid>(activePtr);
                }
                finally
                {
                    _ = LocalFree(activePtr);
                }
            }

            uint index = 0;
            uint bufSize = (uint)Marshal.SizeOf<Guid>();
            IntPtr guidBuf = Marshal.AllocHGlobal((int)bufSize);
            try
            {
                while (index < 32)
                {
                    uint status = PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, AccessScheme, index, guidBuf, ref bufSize);
                    if (status != 0) break;

                    Guid schemeGuid = Marshal.PtrToStructure<Guid>(guidBuf);
                    string name = ReadFriendlyName(schemeGuid);
                    result.Add(new PowerSchemeInfo(schemeGuid, name, schemeGuid == activeGuid));
                    index++;
                    bufSize = (uint)Marshal.SizeOf<Guid>();
                }
            }
            finally
            {
                Marshal.FreeHGlobal(guidBuf);
            }
        }
        catch { }

        return result;
    }

    public bool TrySetActiveScheme(Guid schemeGuid, out string errorMessage)
    {
        errorMessage = string.Empty;
        try
        {
            uint status = PowerSetActiveScheme(IntPtr.Zero, ref schemeGuid);
            if (status == 0)
            {
                return true;
            }

            errorMessage = $"Energieprofil konnte nicht aktiviert werden (Win32-Code {status}).";
            return false;
        }
        catch (Exception ex)
        {
            errorMessage = $"Energieprofil-Wechsel fehlgeschlagen: {ex.Message}";
            return false;
        }
    }

    internal static string ReadFriendlyName(Guid schemeGuid)
    {
        try
        {
            uint size = 0;
            uint probe = PowerReadFriendlyName(IntPtr.Zero, ref schemeGuid, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref size);
            if (probe != 0 && probe != 234 /* ERROR_MORE_DATA */) return "Standard";
            if (size == 0 || size > 4096) return "Standard";

            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PowerReadFriendlyName(IntPtr.Zero, ref schemeGuid, IntPtr.Zero, IntPtr.Zero, buf, ref size) == 0)
                {
                    return Marshal.PtrToStringUni(buf)?.TrimEnd('\0') ?? "Standard";
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        catch { }
        return "Standard";
    }

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerEnumerate(IntPtr rootPowerKey, IntPtr schemeGuid, IntPtr subGroupOfPowerSettingsGuid, uint accessFlags, uint index, IntPtr buffer, ref uint bufferSize);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadFriendlyName(IntPtr rootPowerKey, ref Guid schemeGuid, IntPtr subGroupGuid, IntPtr settingGuid, IntPtr buffer, ref uint bufferSize);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(IntPtr userRootPowerKey, ref Guid schemeGuid);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);
}
