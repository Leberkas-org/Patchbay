namespace Patchbay.Midea.Sample.Services;

using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;

public static class LanDiscovery
{
    public const string DefaultToken =
        "ee755a84a115703768bcc7c6c13d3d629aa416f1e2fd798beb9f78cbb1381d09"
        + "1cc245d7b063aad2a900e5b498fbd936c811f5d504b2e656d4f33b3bbc6d1da3";

    public const string DefaultKey =
        "ed37bd31558a4b039aaf4e7a7a59aa7a75fd9101682045f69baf45d28380ae5c";

    private static readonly byte[] BroadcastMsg =
    [
        0x5A, 0x5A, 0x01, 0x11, 0x48, 0x00, 0x92, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x7F, 0x75, 0xBD, 0x6B, 0x3E, 0x4F, 0x8B, 0x76,
        0x2E, 0x84, 0x9C, 0x6E, 0x57, 0x8D, 0x65, 0x90,
        0x03, 0x6E, 0x9D, 0x43, 0x42, 0xA5, 0x0F, 0x1F,
        0x56, 0x9E, 0xB8, 0xEC, 0x91, 0x8E, 0x92, 0xE5,
    ];

    private static readonly byte[] DiscoveryKey =
        Convert.FromHexString("6a92ef406bad2f0359baad994171ea6d");

    public static async Task<List<DiscoveredDevice>> DiscoverAsync(
        TimeSpan? timeout = null, string? target = null, CancellationToken ct = default)
    {
        var devices = new Dictionary<ulong, DiscoveredDevice>();
        var wait = timeout ?? TimeSpan.FromSeconds(5);

        using var sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        sock.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast, true);
        sock.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        sock.Bind(new IPEndPoint(IPAddress.Any, 0));

        var addresses = target != null
            ? [IPAddress.Parse(target)]
            : GetBroadcastAddresses();

        foreach (var addr in addresses)
        {
            try
            {
                await sock.SendToAsync(BroadcastMsg, new IPEndPoint(addr, 6445), ct);
                await sock.SendToAsync(BroadcastMsg, new IPEndPoint(addr, 20086), ct);
            }
            catch
            {
                // skip unreachable interfaces
            }
        }

        Console.WriteLine($"[LanDiscovery] Sent probe to {addresses.Count} address(es): {string.Join(", ", addresses)}");

        var buf = new byte[512];
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(wait);

        while (!cts.Token.IsCancellationRequested)
        {
            try
            {
                var result = await sock.ReceiveFromAsync(buf, new IPEndPoint(IPAddress.Any, 0), cts.Token);
                var data = buf.AsSpan(0, result.ReceivedBytes);
                var ip = ((IPEndPoint)result.RemoteEndPoint!).Address.ToString();

                var device = ParseResponse(data, ip);
                if (device != null && !devices.ContainsKey(device.DeviceId))
                {
                    devices[device.DeviceId] = device;
                    Console.WriteLine($"[LanDiscovery] Found: {device.DeviceId} at {device.Ip}:{device.Port} model={device.Model}");
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LanDiscovery] Receive error: {ex.Message}");
            }
        }

        Console.WriteLine($"[LanDiscovery] Discovery complete, found {devices.Count} device(s)");
        return [.. devices.Values];
    }

    private static DiscoveredDevice? ParseResponse(ReadOnlySpan<byte> raw, string ip)
    {
        if (raw.Length < 104) return null;

        int protocol;
        Span<byte> data;

        if (raw[0] == 0x5A && raw[1] == 0x5A)
        {
            protocol = 2;
            data = raw.ToArray();
        }
        else if (raw[0] == 0x83 && raw[1] == 0x70 && raw[8] == 0x5A && raw[9] == 0x5A)
        {
            protocol = 3;
            data = raw[8..^16].ToArray();
        }
        else
        {
            return null;
        }

        if (data.Length < 56) return null;

        var deviceId = ReadUInt48LittleEndian(data[20..26]);

        var encrypted = data[40..^16].ToArray();
        if (encrypted.Length == 0 || encrypted.Length % 16 != 0) return null;

        byte[] reply;
        try
        {
            using var aes = Aes.Create();
            aes.Key = DiscoveryKey;
            reply = aes.DecryptEcb(encrypted, PaddingMode.PKCS7);
        }
        catch
        {
            return null;
        }

        if (reply.Length < 41) return null;

        var ssidLen = reply[40];
        if (reply.Length < 41 + ssidLen) return null;

        var port = BinaryPrimitives.ReadInt32LittleEndian(reply.AsSpan(4));
        var sn = System.Text.Encoding.UTF8.GetString(reply, 8, 32).TrimEnd('\0');
        var model = System.Text.Encoding.UTF8.GetString(reply, 17, 8).TrimEnd('\0');
        var ssid = System.Text.Encoding.UTF8.GetString(reply, 41, ssidLen);
        var deviceType = ssid.Contains('_') ? ssid.Split('_')[1] : "";

        return new DiscoveredDevice
        {
            DeviceId = deviceId,
            Ip = ip,
            Port = port > 0 ? port : 6444,
            Protocol = protocol,
            Model = model,
            Sn = sn,
            Ssid = ssid,
            DeviceType = deviceType
        };
    }

    private static List<IPAddress> GetBroadcastAddresses()
    {
        var result = new List<IPAddress> { IPAddress.Broadcast };

        try
        {
            foreach (var iface in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (iface.OperationalStatus != OperationalStatus.Up) continue;
                if (iface.NetworkInterfaceType is NetworkInterfaceType.Loopback) continue;

                foreach (var addr in iface.GetIPProperties().UnicastAddresses)
                {
                    if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var ip = addr.Address.GetAddressBytes();
                    var mask = addr.IPv4Mask.GetAddressBytes();
                    var broadcast = new byte[4];
                    for (int i = 0; i < 4; i++)
                        broadcast[i] = (byte)(ip[i] | ~mask[i]);
                    result.Add(new IPAddress(broadcast));
                }
            }
        }
        catch
        {
            // fallback to global broadcast only
        }

        return result;
    }

    private static ulong ReadUInt48LittleEndian(ReadOnlySpan<byte> source)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(source)
               | ((ulong)BinaryPrimitives.ReadUInt16LittleEndian(source[4..]) << 32);
    }
}

public sealed record DiscoveredDevice
{
    public ulong DeviceId { get; init; }
    public string Ip { get; init; } = "";
    public int Port { get; init; } = 6444;
    public int Protocol { get; init; }
    public string Model { get; init; } = "";
    public string Sn { get; init; } = "";
    public string Ssid { get; init; } = "";
    public string DeviceType { get; init; } = "";
}
