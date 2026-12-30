using System.Diagnostics;

namespace Nox.Platform.Windows;

/// <summary>
/// Schützt kritische Windows-Prozesse und Sicherheitsdienste vor versehentlichem Beenden
/// im Nox System Monitor.
/// </summary>
public static class WindowsProcessSafetyService
{
    private static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Idle",
        "System",
        "Registry",
        "smss",
        "csrss",
        "wininit",
        "winlogon",
        "services",
        "lsass",
        "svchost",
        "dwm",
        "explorer",
        "audiodg",
        "fontdrvhost",
        "sihost",
        "ctfmon",
        "MsMpEng",
        "NisSrv",
        "SecurityHealthService",
        "SecurityHealthSystray",
        "Nox"
    };

    public static bool IsProtectedProcess(string processName, int pid)
    {
        if (pid <= 4 || pid == Environment.ProcessId) return true;
        string clean = (processName ?? string.Empty).Trim();
        if (clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) clean = clean[..^4];
        return ProtectedNames.Contains(clean);
    }

    public static bool TryTerminateProcess(int pid, string expectedName, out string message)
    {
        if (IsProtectedProcess(expectedName, pid))
        {
            message = $"Geschützter Systemprozess ‚{expectedName}‘ (PID {pid}) darf nicht beendet werden.";
            return false;
        }

        try
        {
            using var proc = Process.GetProcessById(pid);
            if (!string.Equals(proc.ProcessName, expectedName, StringComparison.OrdinalIgnoreCase))
            {
                message = "Prozess-ID wurde inzwischen neu vergeben — abgebrochen.";
                return false;
            }

            if (proc.CloseMainWindow())
            {
                if (proc.WaitForExit(1800))
                {
                    message = $"‚{expectedName}‘ (PID {pid}) wurde sauber beendet.";
                    return true;
                }
            }

            proc.Kill(entireProcessTree: false);
            message = $"‚{expectedName}‘ (PID {pid}) wurde beendet.";
            return true;
        }
        catch (Exception ex)
        {
            message = $"Konnte ‚{expectedName}‘ nicht beenden: {ex.Message}";
            return false;
        }
    }
}
