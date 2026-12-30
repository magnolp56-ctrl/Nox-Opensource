using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Nox.Connect;

/// <summary>Nur numerische, private IPv4-Adressen. Die öffentliche Einladung enthält kein Geheimnis.</summary>
public sealed record ConnectAddress(IPAddress Address, int Port, string PublicKeyId)
{
    public const int DefaultPort = 47681;

    public static bool IsLocal(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        byte[] ip = address.GetAddressBytes();
        return ip[0] is 10 or 127 || (ip[0] == 172 && ip[1] is >= 16 and <= 31) || (ip[0] == 192 && ip[1] == 168);
    }

    public static IReadOnlyList<IPAddress> LocalInterfaces() =>
        NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address).Where(a => IsLocal(a) && !IPAddress.IsLoopback(a)).Distinct().ToList();

    public static ConnectAddress Parse(string invitation)
    {
        string[] fields = invitation.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 3 || fields[0] != "NOX1" ||
            !IPEndPoint.TryParse(fields[1], out var endpoint) || endpoint.ToString() != fields[1] ||
            !IsLocal(endpoint.Address) || endpoint.Port < 1024 ||
            (!IPAddress.IsLoopback(endpoint.Address) && endpoint.Port != DefaultPort) ||
            fields[2].Length != 64 || !fields[2].All(char.IsAsciiHexDigit))
            throw new FormatException("Ungültige Einladung. Bitte die vollständige NOX1-Zeile übernehmen.");
        return new ConnectAddress(endpoint.Address, endpoint.Port, fields[2].ToUpperInvariant());
    }

    public override string ToString() => FormattableString.Invariant($"NOX1 {Address}:{Port} {PublicKeyId}");
}
