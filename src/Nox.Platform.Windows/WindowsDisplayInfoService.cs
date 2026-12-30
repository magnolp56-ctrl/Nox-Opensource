using System.Runtime.InteropServices;
using Nox.Contracts.Platform;

namespace Nox.Platform.Windows;

/// <summary>
/// Ermittelt reale Monitoranzahl, Auflösung und DPI-Skalierung über Win32 User32.
/// </summary>
public sealed class WindowsDisplayInfoService : IDisplayInfoService
{
    private const int SmCxScreen = 0;
    private const int SmCyScreen = 1;
    private const int SmCMonitors = 80;

    public DisplayInfo GetDisplayInfo()
    {
        int monitors = Math.Max(1, GetSystemMetrics(SmCMonitors));
        int w = GetSystemMetrics(SmCxScreen);
        int h = GetSystemMetrics(SmCyScreen);
        uint dpi = 96;
        try
        {
            uint measured = GetDpiForSystem();
            if (measured >= 72 && measured <= 480) dpi = measured;
        }
        catch { }

        double scale = Math.Round(dpi / 96.0 * 100.0, 0);
        return new DisplayInfo(monitors, w, h, dpi, scale);
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();
}
