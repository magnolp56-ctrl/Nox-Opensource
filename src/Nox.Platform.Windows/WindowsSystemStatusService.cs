using Microsoft.Win32;

namespace Nox.Platform.Windows;

public sealed record WindowsUpdateSecuritySnapshot(
    string WindowsEdition,
    string DisplayVersion,
    string BuildText,
    bool RebootPending,
    string DefenderStatus,
    string FirewallStatus);

/// <summary>
/// Schreibgeschützte Delegation von Windows Update & Sicherheitsstatus (keine Veränderung!).
/// Nox ersetzt ausdrücklich weder Windows Update noch Microsoft Defender oder die Firewall.
/// </summary>
public static class WindowsSystemStatusService
{
    public static WindowsUpdateSecuritySnapshot GetSnapshot()
    {
        string edition = "Windows 11";
        string displayVersion = "—";
        string buildText = Environment.OSVersion.Version.ToString();

        try
        {
            using RegistryKey? cv = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (cv is not null)
            {
                edition = cv.GetValue("ProductName")?.ToString() ?? edition;
                displayVersion = cv.GetValue("DisplayVersion")?.ToString() ?? displayVersion;
                string? curBuild = cv.GetValue("CurrentBuild")?.ToString();
                string? ubr = cv.GetValue("UBR")?.ToString();
                if (int.TryParse(curBuild, out int b) && b >= 22000 && edition.Contains("Windows 10", StringComparison.OrdinalIgnoreCase))
                {
                    edition = edition.Replace("Windows 10", "Windows 11", StringComparison.OrdinalIgnoreCase);
                }
                if (!string.IsNullOrEmpty(curBuild)) buildText = ubr is not null ? $"{curBuild}.{ubr}" : curBuild;
            }
        }
        catch { }

        bool rebootPending = false;
        try
        {
            using RegistryKey? wu = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired");
            if (wu is not null) rebootPending = true;
            using RegistryKey? cbs = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending");
            if (cbs is not null) rebootPending = true;
        }
        catch { }

        string defender = "Unbekannt";
        try
        {
            using RegistryKey? defKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WinDefend");
            int? startVal = defKey?.GetValue("Start") as int?;
            defender = startVal == 2
                ? "Dienst konfiguriert (siehe Windows-Sicherheit für Drittanbieter-AV)"
                : "Passiv / ggf. durch anderes Antivirenprogramm ersetzt";
        }
        catch { }

        string firewall = "Unbekannt";
        try
        {
            using RegistryKey? fw = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\StandardProfile");
            object? en = fw?.GetValue("EnableFirewall");
            firewall = en is int i && i == 1 ? "Aktiv (Standardprofil)" : "Deaktiviert oder verwaltet";
        }
        catch { }

        return new WindowsUpdateSecuritySnapshot(edition, displayVersion, buildText, rebootPending, defender, firewall);
    }
}
