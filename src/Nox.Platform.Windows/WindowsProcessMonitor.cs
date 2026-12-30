using System.Diagnostics;
using Nox.Contracts.Platform;

namespace Nox.Platform.Windows;

/// <summary>
/// Sichere, schreibgeschützte Erkennung laufender Windows-Prozesse (keine Adminrechte, keine Injection).
/// </summary>
public sealed class WindowsProcessMonitor : IProcessMonitor
{
    public IReadOnlyList<RunningProcessInfo> GetRunningProcesses(int maxCount = 60)
    {
        List<RunningProcessInfo> list = [];
        foreach (Process proc in Process.GetProcesses())
        {
            using (proc)
            {
                try
                {
                    long ws = proc.WorkingSet64;
                    string? title = null;
                    try { title = string.IsNullOrWhiteSpace(proc.MainWindowTitle) ? null : proc.MainWindowTitle; } catch { }
                    double? cpuSec = null;
                    try { cpuSec = proc.TotalProcessorTime.TotalSeconds; } catch { }

                    list.Add(new RunningProcessInfo(proc.Id, proc.ProcessName, title, ws, cpuSec));
                }
                catch
                {
                    // Geschützte Systemprozesse werden sauber übersprungen.
                }
            }
        }

        return list
            .OrderByDescending(p => p.WorkingSetBytes)
            .Take(Math.Clamp(maxCount, 1, 200))
            .ToList();
    }

    public IReadOnlyList<RunningProcessInfo> FindByProcessNames(IEnumerable<string> processNames)
    {
        HashSet<string> targets = processNames
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.Trim().EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? n.Trim()[..^4]
                : n.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (targets.Count == 0)
        {
            return [];
        }

        List<RunningProcessInfo> matches = [];
        foreach (string name in targets)
        {
            try
            {
                foreach (Process proc in Process.GetProcessesByName(name))
                {
                    using (proc)
                    {
                        try
                        {
                            string? title = null;
                            try { title = string.IsNullOrWhiteSpace(proc.MainWindowTitle) ? null : proc.MainWindowTitle; } catch { }
                            matches.Add(new RunningProcessInfo(proc.Id, proc.ProcessName, title, proc.WorkingSet64, null));
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        return matches;
    }
}
