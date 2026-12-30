using System.Management;
using Nox.Contracts.Platform;

namespace Nox.Platform.Windows;

/// <summary>
/// Dokumentierte Hardware-Bildschirmhelligkeit über Windows WMI (root\WMI).
/// Fällt sauber zurück, falls der Monitor/Treiber keine Software-Helligkeitssteuerung anbietet.
/// </summary>
public sealed class WindowsBrightnessService : IBrightnessService
{
    public BrightnessSnapshot GetBrightness()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
            foreach (ManagementObject obj in searcher.Get().Cast<ManagementObject>())
            {
                using (obj)
                {
                    int current = Convert.ToInt32(obj["CurrentBrightness"], System.Globalization.CultureInfo.InvariantCulture);
                    return new BrightnessSnapshot(true, Math.Clamp(current, 0, 100), "Bereit (WMI-Display).");
                }
            }

            return new BrightnessSnapshot(false, 0, "Keine steuerbare Display-Helligkeit erkannt.");
        }
        catch (Exception ex)
        {
            return new BrightnessSnapshot(false, 0, $"Helligkeit nicht direkt steuerbar: {ex.Message}");
        }
    }

    public bool TrySetBrightness(int levelPercent, out string errorMessage)
    {
        errorMessage = string.Empty;
        byte target = (byte)Math.Clamp(levelPercent, 5, 100);
        try
        {
            using var mclass = new ManagementClass("root\\WMI", "WmiMonitorBrightnessMethods", null);
            foreach (ManagementObject instance in mclass.GetInstances().Cast<ManagementObject>())
            {
                using (instance)
                {
                    instance.InvokeMethod("WmiSetBrightness", [1u, target]);
                    return true;
                }
            }

            errorMessage = "Kein unterstütztes Display für WmiSetBrightness gefunden.";
            return false;
        }
        catch (Exception ex)
        {
            errorMessage = $"Helligkeit konnte nicht gesetzt werden: {ex.Message}";
            return false;
        }
    }
}
