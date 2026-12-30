using System.Diagnostics;
using Nox.Contracts.Platform;
using Nox.Security;

namespace Nox.Platform.Windows;

/// <summary>
/// Startet Anwendungen, Windows-Einstellungen und Datei-Explorer sicher über ShellExecute.
/// </summary>
public sealed class WindowsProcessLauncher : IProcessLauncher
{
    public bool TryLaunchApp(InstalledAppEntry app, out string errorMessage)
    {
        errorMessage = string.Empty;
        if (app is null || string.IsNullOrWhiteSpace(app.LaunchTarget))
        {
            errorMessage = "Ungültiger Anwendungseintrag.";
            return false;
        }

        try
        {
            string target = app.LaunchTarget.Trim();
            if (target.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase))
            {
                return TryOpenWindowsSettings(target, out errorMessage);
            }

            var psi = new ProcessStartInfo
            {
                FileName = target,
                Arguments = app.Arguments ?? string.Empty,
                UseShellExecute = true
            };
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Start fehlgeschlagen: {ex.Message}";
            return false;
        }
    }

    public bool TryOpenWindowsSettings(string msSettingsUri, out string errorMessage)
    {
        errorMessage = string.Empty;
        if (!InputValidator.IsAllowedMsSettingsUri(msSettingsUri))
        {
            errorMessage = "Ungültige ms-settings-URI blockiert.";
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = msSettingsUri, UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Windows-Einstellungen konnten nicht geöffnet werden: {ex.Message}";
            return false;
        }
    }

    public bool TryRevealPath(string path, out string errorMessage)
    {
        errorMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            errorMessage = "Pfad ist leer.";
            return false;
        }

        try
        {
            string full = Path.GetFullPath(path);
            if (!Directory.Exists(full) && !File.Exists(full))
            {
                errorMessage = "Pfad existiert nicht.";
                return false;
            }

            string args = File.Exists(full) ? $"/select,\"{full}\"" : $"\"{full}\"";
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = args, UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Ordner konnte nicht geöffnet werden: {ex.Message}";
            return false;
        }
    }

    public bool TryOpenExplorerTaskbarOrFolder(out string errorMessage)
    {
        errorMessage = string.Empty;
        try
        {
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Windows-Explorer konnte nicht gestartet werden: {ex.Message}";
            return false;
        }
    }
}
