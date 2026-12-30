using System.Diagnostics;
using Nox.Core;
using Nox.Platform.Windows;

namespace Nox.Recovery;

/// <summary>
/// Eigenständiges Wiederherstellungs- und Sicherheitswerkzeug für Nox.
/// Bewusst OHNE WinUI 3 / Windows App SDK, damit es auch bei UI-Fehlern immer startet.
/// </summary>
internal static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var paths = new NoxPaths();
        var autostart = new WindowsAutostartService();

        if (args.Length > 0)
        {
            return HandleArgs(args, paths, autostart);
        }

        Console.WriteLine("================================================");
        Console.WriteLine("  NOX RECOVERY — Unabhängiges Rettungswerkzeug");
        Console.WriteLine("================================================");
        PrintStatus(paths, autostart);
        Console.WriteLine();
        Console.WriteLine("[1] Laufende Nox-Prozesse sicher beenden");
        Console.WriteLine("[2] Nox-Autostart deaktivieren");
        Console.WriteLine("[3] Nox-Einstellungen auf Standard zurücksetzen");
        Console.WriteLine("[4] Windows-Explorer sicher öffnen / prüfen");
        Console.WriteLine("[5] Protokollordner öffnen");
        Console.WriteLine("[0] Beenden");
        Console.Write("\nAuswahl: ");

        string? choice = Console.ReadLine()?.Trim();
        return choice switch
        {
            "1" => TerminateNoxProcesses(),
            "2" => DisableAutostart(autostart),
            "3" => ResetSettings(paths),
            "4" => EnsureExplorer(),
            "5" => OpenLogs(paths),
            _ => 0
        };
    }

    private static int HandleArgs(string[] args, NoxPaths paths, WindowsAutostartService autostart)
    {
        string cmd = args[0].ToLowerInvariant();
        return cmd switch
        {
            "--status" => PrintStatus(paths, autostart),
            "--terminate" => TerminateNoxProcesses(),
            "--disable-autostart" => DisableAutostart(autostart),
            "--reset-ui" => ResetSettings(paths),
            "--restore-desktop" => EnsureExplorer(),
            "--open-logs" => OpenLogs(paths),
            "--help" or "-h" => PrintHelp(),
            _ => PrintHelp()
        };
    }

    private static int PrintHelp()
    {
        Console.WriteLine("Nox.Recovery Optionen:");
        Console.WriteLine("  --status             Aktuellen Nox-Sicherheitsstatus anzeigen");
        Console.WriteLine("  --terminate          Laufende Nox.Desktop/Nox Prozesse beenden");
        Console.WriteLine("  --disable-autostart  Benutzer-Autostart entfernen");
        Console.WriteLine("  --reset-ui           settings.json sichern & auf Standard zurücksetzen");
        Console.WriteLine("  --restore-desktop    Prüfen/starten von explorer.exe");
        Console.WriteLine("  --open-logs          Nox-Protokollordner öffnen");
        return 0;
    }

    private static int PrintStatus(NoxPaths paths, WindowsAutostartService autostart)
    {
        Process[] noxProcs = GetNoxProcesses();
        Process[] explorerProcs = Process.GetProcessesByName("explorer");
        Console.WriteLine($"Laufende Nox-Prozesse : {noxProcs.Length}");
        Console.WriteLine($"Windows-Explorer aktiv: {(explorerProcs.Length > 0 ? "Ja" : "Nein")}");
        Console.WriteLine($"Autostart aktiviert   : {(autostart.IsEnabled() ? "Ja" : "Nein (Empfohlen)")}");
        Console.WriteLine($"Konfigurationsdatei   : {paths.SettingsFilePath} ({(File.Exists(paths.SettingsFilePath) ? "vorhanden" : "noch nicht erstellt")})");
        Console.WriteLine($"Datenbank             : {paths.DatabaseFilePath} ({(File.Exists(paths.DatabaseFilePath) ? "vorhanden" : "noch nicht erstellt")})");
        Console.WriteLine($"Protokollordner       : {paths.LogsDirectory}");
        return 0;
    }

    private static int TerminateNoxProcesses()
    {
        Process[] procs = GetNoxProcesses();
        if (procs.Length == 0)
        {
            Console.WriteLine("Keine laufenden Nox-Prozesse gefunden.");
            return 0;
        }

        foreach (Process p in procs)
        {
            try
            {
                if (!p.CloseMainWindow())
                {
                    p.Kill(entireProcessTree: true);
                }
                else if (!p.WaitForExit(3000))
                {
                    p.Kill(entireProcessTree: true);
                }
                Console.WriteLine($"Prozess beendet: {p.ProcessName} (PID {p.Id})");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Fehler bei PID {p.Id}: {ex.Message}");
            }
        }
        return 0;
    }

    private static int DisableAutostart(WindowsAutostartService autostart)
    {
        bool ok = autostart.TrySetEnabled(false, string.Empty, out string err);
        Console.WriteLine(ok ? "Nox-Autostart wurde deaktiviert." : $"Fehler: {err}");
        return ok ? 0 : 1;
    }

    private static int ResetSettings(NoxPaths paths)
    {
        paths.EnsureDirectories();
        if (File.Exists(paths.SettingsFilePath))
        {
            string backup = Path.Combine(paths.BackupsDirectory, $"settings-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
            File.Copy(paths.SettingsFilePath, backup, overwrite: true);
            Console.WriteLine($"Backup erstellt: {backup}");
        }

        var store = new NoxSettingsStore(paths);
        store.ResetToDefaultsAsync().GetAwaiter().GetResult();
        Console.WriteLine("Nox-Einstellungen wurden sicher auf Standard zurückgesetzt.");
        return 0;
    }

    private static int EnsureExplorer()
    {
        if (Process.GetProcessesByName("explorer").Length > 0)
        {
            Console.WriteLine("Windows-Explorer läuft bereits normal.");
            return 0;
        }

        Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
        Console.WriteLine("Windows-Explorer wurde gestartet.");
        return 0;
    }

    private static int OpenLogs(NoxPaths paths)
    {
        paths.EnsureDirectories();
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{paths.LogsDirectory}\"") { UseShellExecute = true });
        Console.WriteLine($"Öffne: {paths.LogsDirectory}");
        return 0;
    }

    private static Process[] GetNoxProcesses()
    {
        int myPid = Environment.ProcessId;
        return Process.GetProcessesByName("Nox")
            .Concat(Process.GetProcessesByName("Nox.Desktop"))
            .Where(p => p.Id != myPid)
            .ToArray();
    }
}
