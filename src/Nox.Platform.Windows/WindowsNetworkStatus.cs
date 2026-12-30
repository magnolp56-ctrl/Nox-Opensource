using System.Diagnostics;
using System.Net.NetworkInformation;
using Nox.Contracts.Platform;

namespace Nox.Platform.Windows;

/// <summary>
/// Liest realen Netzwerk- und WLAN-Status ohne invasive Treibereingriffe.
/// </summary>
public sealed class WindowsNetworkStatus : INetworkStatusService
{
    private DateTimeOffset _lastSsidCheck = DateTimeOffset.MinValue;
    private string? _cachedSsid;

    public NetworkStateSnapshot GetState()
    {
        try
        {
            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            NetworkInterface? active = interfaces
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                            n.NetworkInterfaceType is not NetworkInterfaceType.Loopback and not NetworkInterfaceType.Tunnel)
                .OrderByDescending(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                .ThenByDescending(n => n.Speed)
                .FirstOrDefault();

            if (active is null)
            {
                return new NetworkStateSnapshot(false, false, "Keine Verbindung", "-", null, "-", "Offline");
            }

            bool isWifi = active.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
            string typeLabel = isWifi ? "WLAN" : active.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "Ethernet" : active.NetworkInterfaceType.ToString();
            string speedText = active.Speed > 0 ? $"{active.Speed / 1_000_000d:0} Mbit/s" : "Unbekannt";
            string? ssid = isWifi ? TryReadWifiSsidCached() : null;

            return new NetworkStateSnapshot(
                IsConnected: true,
                HasWifi: isWifi,
                ConnectionType: typeLabel,
                AdapterName: active.Description,
                SsidOrNetworkName: ssid,
                LinkSpeedText: speedText,
                StatusMessage: ssid is not null ? $"Verbunden mit {ssid}" : $"Verbunden ({typeLabel})");
        }
        catch (Exception ex)
        {
            return new NetworkStateSnapshot(false, false, "Unbekannt", "-", null, "-", ex.Message);
        }
    }

    private string? TryReadWifiSsidCached()
    {
        if (DateTimeOffset.UtcNow - _lastSsidCheck < TimeSpan.FromSeconds(30))
        {
            return _cachedSsid;
        }

        _lastSsidCheck = DateTimeOffset.UtcNow;
        try
        {
            var psi = new ProcessStartInfo("netsh", "wlan show interfaces")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using Process? p = Process.Start(psi);
            if (p is null) return null;
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(1500);

            foreach (string rawLine in output.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.StartsWith("SSID", StringComparison.OrdinalIgnoreCase) &&
                    !line.StartsWith("BSSID", StringComparison.OrdinalIgnoreCase))
                {
                    int idx = line.IndexOf(':');
                    if (idx > 0 && idx + 1 < line.Length)
                    {
                        string ssid = line[(idx + 1)..].Trim();
                        _cachedSsid = string.IsNullOrWhiteSpace(ssid) ? null : ssid;
                        return _cachedSsid;
                    }
                }
            }
        }
        catch { }

        _cachedSsid = null;
        return null;
    }
}
