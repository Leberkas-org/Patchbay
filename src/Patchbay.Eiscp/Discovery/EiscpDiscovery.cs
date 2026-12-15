using System.Net;
using System.Net.Sockets;
using System.Text;
using Patchbay.Eiscp.Connection;
using Patchbay.Eiscp.Framing;

namespace Patchbay.Eiscp.Discovery;

internal static class EiscpDiscovery
{
    public static async Task<IReadOnlyList<EiscpEndpoint>> DiscoverAsync(
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        var discoveryPacket = BuildDiscoveryPacket();
        var endpoints = new List<EiscpEndpoint>();

        using var udp = new UdpClient();
        udp.EnableBroadcast = true;
        udp.Client.ReceiveTimeout = (int)timeout.TotalMilliseconds;

        await udp.SendAsync(
            discoveryPacket,
            discoveryPacket.Length,
            new IPEndPoint(IPAddress.Broadcast, EiscpEndpoint.DefaultPort));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);

        try
        {
            while (!cts.Token.IsCancellationRequested)
            {
                var result = await udp.ReceiveAsync(cts.Token);
                var endpoint = ParseDiscoveryResponse(result.Buffer, result.RemoteEndPoint);
                if (endpoint is not null)
                    endpoints.Add(endpoint);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Timeout expired — return what we found
        }

        return endpoints;
    }

    private static byte[] BuildDiscoveryPacket()
    {
        // eISCP discovery: send "!xECNQSTN" as the body
        var body = "!xECNQSTN\r\n";
        var bodyBytes = Encoding.ASCII.GetBytes(body);

        var packet = new byte[EiscpFrame.HeaderSize + bodyBytes.Length];
        Encoding.ASCII.GetBytes("ISCP", packet);
        // Header size = 16 (big-endian)
        packet[4] = 0; packet[5] = 0; packet[6] = 0; packet[7] = 16;
        // Data size
        var dataSize = bodyBytes.Length;
        packet[8] = (byte)(dataSize >> 24);
        packet[9] = (byte)(dataSize >> 16);
        packet[10] = (byte)(dataSize >> 8);
        packet[11] = (byte)dataSize;
        // Version
        packet[12] = EiscpFrame.Version;
        // Body
        bodyBytes.CopyTo(packet, EiscpFrame.HeaderSize);

        return packet;
    }

    internal static EiscpEndpoint? ParseDiscoveryResponse(byte[] data, IPEndPoint sender)
    {
        if (data.Length < EiscpFrame.HeaderSize + 5)
            return null;

        // Check magic
        if (data[0] != 'I' || data[1] != 'S' || data[2] != 'C' || data[3] != 'P')
            return null;

        var dataSize = (data[8] << 24) | (data[9] << 16) | (data[10] << 8) | data[11];
        if (data.Length < EiscpFrame.HeaderSize + dataSize)
            return null;

        var body = Encoding.ASCII.GetString(data, EiscpFrame.HeaderSize, dataSize);

        // Strip prefix and terminator
        body = body.TrimStart('!');
        if (body.Length > 0)
            body = body[1..]; // skip unit type character
        body = body.TrimEnd('\r', '\n', '\x1a');

        // Expected format: ECN<model>/<port>/<area>/<mac>
        if (!body.StartsWith("ECN"))
            return null;

        var payload = body[3..];
        var parts = payload.Split('/');
        if (parts.Length < 2)
            return null;

        var model = parts[0];
        int.TryParse(parts[1], out var port);
        if (port == 0) port = EiscpEndpoint.DefaultPort;

        return new EiscpEndpoint(
            Address: sender.Address,
            Port: port,
            Model: model);
    }
}
