using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nox.Contracts.Platform;
using Nox.Contracts.Security;

namespace Nox.Connect;

internal sealed record Peer(string Id, string Ip, int Port, bool ReceiveText, DateTimeOffset Seen)
{
    [JsonIgnore]
    public ConnectAddress Endpoint => new(IPAddress.Parse(Ip), Port, Id);
    [JsonIgnore]
    public NoxPairedDeviceDescriptor Descriptor => new(Id, $"Nox · {Id[..8]}", "Windows",
        ReceiveText ? NoxDeviceTrustState.PairedApproved : NoxDeviceTrustState.PairedRestricted,
        ReceiveText ? ["handoff.text.receive"] : [], Seen);
}

/// <summary>Nur öffentliche Schlüsselkennungen und Freigaben. Keine Nachrichten oder Kopplungscodes.</summary>
internal sealed class DeviceRegistry(string path, ISecretProtector protector)
{
    private sealed record Snapshot(int Version, Peer[] Devices);
    private Dictionary<string, Peer>? _peers;

    private Dictionary<string, Peer> Peers => _peers ??= Read();

    private Dictionary<string, Peer> Read()
    {
        if (!File.Exists(path)) return [];
        if (new FileInfo(path).Length > 128 * 1024) throw new InvalidDataException("Gerätedatei zu groß.");
        var data = JsonSerializer.Deserialize<Snapshot>(protector.Unprotect(File.ReadAllBytes(path)));
        if (data is not { Version: 1, Devices.Length: <= 64 }) throw new InvalidDataException("Unbekanntes Geräteformat.");
        Dictionary<string, Peer> peers = [];
        foreach (var device in data.Devices)
        {
            if (device is null || device.Id is not { Length: 64 } || !device.Id.All(char.IsAsciiHexDigit) ||
                !IPAddress.TryParse(device.Ip, out var address) || !ConnectAddress.IsLocal(address) ||
                device.Port is < 1024 or > 65535 ||
                (!IPAddress.IsLoopback(address) && device.Port != ConnectAddress.DefaultPort) ||
                !peers.TryAdd(device.Id, device))
                throw new InvalidDataException("Ungültiger Geräteeintrag.");
        }
        return peers;
    }

    public Peer? Find(string id) => Peers.GetValueOrDefault(id);

    public NoxPairedDeviceDescriptor[] List() =>
        Peers.Values.OrderByDescending(p => p.Seen).Select(p => p.Descriptor).ToArray();

    public void Save(Peer peer)
    {
        var next = new Dictionary<string, Peer>(Peers) { [peer.Id] = peer };
        if (next.Count > 64) throw new InvalidOperationException("Die Geräteliste ist voll.");
        Write(next);
    }

    public void Revoke(string id)
    {
        var next = new Dictionary<string, Peer>(Peers);
        if (next.Remove(id)) Write(next);
    }

    private void Write(Dictionary<string, Peer> next)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var snapshot = new Snapshot(1, next.Values.ToArray());
            File.WriteAllBytes(temporary, protector.Protect(JsonSerializer.SerializeToUtf8Bytes(snapshot)));
            File.Move(temporary, path, overwrite: true);
            _peers = next;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
