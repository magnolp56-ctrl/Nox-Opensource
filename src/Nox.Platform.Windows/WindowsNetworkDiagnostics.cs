using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Nox.Platform.Windows;

public sealed record NetworkAdapterDetail(
    string Name,
    string Type,
    string Status,
    string SpeedLabel,
    string IPv4Address,
    string GatewayAddress,
    long BytesReceived,
    long BytesSent);

/// <summary>
/// Echte Netzwerkadapter-, IP-, Durchsatz- und Diagnoseinformationen über dokumentierte .NET/Windows-APIs.
/// </summary>
public static class WindowsNetworkDiagnostics
{
    public static IReadOnlyList<NetworkAdapterDetail> GetAdapters()
    {
        List<NetworkAdapterDetail> list = [];
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                IPInterfaceProperties props = ni.GetIPProperties();
                string ipv4 = props.UnicastAddresses
                    .FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "—";
                string gw = props.GatewayAddresses
                    .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "—";
                long speedMbps = ni.Speed > 0 ? ni.Speed / 1_000_000 : 0;
                IPv4InterfaceStatistics stats = ni.GetIPv4Statistics();
                list.Add(new NetworkAdapterDetail(
                    ni.Name,
                    ni.NetworkInterfaceType.ToString(),
                    ni.OperationalStatus.ToString(),
                    speedMbps > 0 ? $"{speedMbps} Mbit/s" : "—",
                    ipv4,
                    gw,
                    stats.BytesReceived,
                    stats.BytesSent));
            }
        }
        catch { }

        return list.OrderByDescending(a => a.Status == "Up").ToList();
    }

    public static (long RxBytes, long TxBytes) GetTotalThroughputCounters()
    {
        long rx = 0, tx = 0;
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                IPv4InterfaceStatistics st = ni.GetIPv4Statistics();
                rx += st.BytesReceived;
                tx += st.BytesSent;
            }
        }
        catch { }
        return (rx, tx);
    }

    public static async Task<string> RunQuickDiagnosticAsync(string host = "1.1.1.1")
    {
        try
        {
            using var ping = new Ping();
            PingReply reply = await ping.SendPingAsync(host, 2000).ConfigureAwait(false);
            string dnsText = "—";
            try
            {
                IPAddress[] addrs = await Dns.GetHostAddressesAsync("microsoft.com").ConfigureAwait(false);
                dnsText = addrs.Length > 0 ? $"OK ({addrs[0]})" : "Keine Antwort";
            }
            catch (Exception ex) { dnsText = $"Fehler: {ex.Message}"; }

            return reply.Status == IPStatus.Success
                ? $"Ping {host}: OK ({reply.RoundtripTime} ms) · DNS microsoft.com: {dnsText}"
                : $"Ping {host}: {reply.Status} · DNS: {dnsText}";
        }
        catch (Exception ex)
        {
            return $"Netzwerkdiagnose fehlgeschlagen: {ex.Message}";
        }
    }
}
