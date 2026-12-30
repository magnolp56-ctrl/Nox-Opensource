using Microsoft.Win32;
using Nox.Contracts.Platform;

namespace Nox.Platform.Windows;

/// <summary>
/// Benutzerbezogene Autostart-Steuerung (HKCU\...\Run). Standardmäßig DEAKTIVIERT.
/// </summary>
public sealed class WindowsAutostartService : IAutostartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Nox";

    public bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(ValueName) is string val && !string.IsNullOrWhiteSpace(val);
        }
        catch
        {
            return false;
        }
    }

    public bool TrySetEnabled(bool enabled, string executablePath, out string errorMessage)
    {
        errorMessage = string.Empty;
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key is null)
            {
                errorMessage = "Benutzer-Run-Schlüssel konnte nicht geöffnet werden.";
                return false;
            }

            if (enabled)
            {
                if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
                {
                    errorMessage = "Ausführbare Datei existiert nicht.";
                    return false;
                }

                key.SetValue(ValueName, $"\"{executablePath}\"", RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Autostart-Änderung fehlgeschlagen: {ex.Message}";
            return false;
        }
    }
}
