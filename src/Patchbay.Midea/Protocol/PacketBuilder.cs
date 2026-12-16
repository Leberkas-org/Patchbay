namespace Patchbay.Midea.Protocol;

using System.Buffers.Binary;

/// <summary>
/// Builds and parses 5A5A packets: a 40-byte header wrapping an AES-ECB-encrypted
/// inner command, followed by a 16-byte MD5 checksum.
/// Ported from midea-local's <c>PacketBuilder</c>.
/// </summary>
internal static class PacketBuilder
{
    private static readonly V3Security Security = new();

    /// <summary>
    /// Build a 5A5A packet from <paramref name="command"/>.
    /// </summary>
    /// <param name="deviceId">Device ID written at header offset 20 (little-endian uint64).</param>
    /// <param name="command">Inner 0xAA message to encrypt with AES-ECB.</param>
    /// <param name="messageId">Message ID written at header offset 8 (little-endian uint32).</param>
    /// <returns>Complete packet: 40-byte header + encrypted body + 16-byte MD5.</returns>
    public static byte[] Build(ulong deviceId, byte[] command, uint messageId)
    {
        var header = new byte[40];
        header[0] = 0x5A;
        header[1] = 0x5A;
        header[2] = 0x01;
        header[3] = 0x11;
        // header[4..5] = PacketLength, filled in below
        header[6] = 0x20;
        // header[7] = 0x00 (already zero)

        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8), messageId);
        PacketTime().CopyTo(header, 12);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(20), deviceId);
        // header[28..40] = reserved zeros (already zero)

        var encrypted = Security.AesEcbEncrypt(command);

        var packetWithoutMd5 = new byte[header.Length + encrypted.Length];
        header.CopyTo(packetWithoutMd5, 0);
        encrypted.CopyTo(packetWithoutMd5, header.Length);

        // PacketLength = total size INCLUDING the 16-byte MD5 suffix
        BinaryPrimitives.WriteUInt16LittleEndian(
            packetWithoutMd5.AsSpan(4),
            (ushort)(packetWithoutMd5.Length + 16));

        var md5 = Security.Encode32Data(packetWithoutMd5);
        return [.. packetWithoutMd5, .. md5];
    }

    /// <summary>
    /// Parse a 5A5A packet produced by <see cref="Build"/> (or a device response).
    /// </summary>
    /// <param name="packet">Raw packet bytes.</param>
    /// <returns>
    /// A tuple of <c>(messageId, decrypted payload)</c>, or <c>null</c> if the packet
    /// is too short, has wrong magic bytes, or has an empty encrypted body.
    /// </returns>
    public static (uint messageId, byte[] payload)? Parse(byte[] packet)
    {
        // Minimum: 40 header + at least 1 byte encrypted + 16 MD5 = 57, but in practice
        // the encrypted portion is at least one AES block (16 bytes), so min is 72.
        // The spec says min is 56 (40+16), but a 0-byte encrypted body is rejected below.
        if (packet.Length < 56) return null;
        if (packet[0] != 0x5A || packet[1] != 0x5A) return null;

        var messageId = BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(8));
        var encrypted = packet[40..^16]; // skip 40-byte header; strip 16-byte MD5

        if (encrypted.Length == 0) return null;

        var payload = Security.AesEcbDecrypt(encrypted);
        return (messageId, payload);
    }

    /// <summary>
    /// Encode the current UTC timestamp as 8 bytes in reverse two-digit order.
    /// Matches the Python <c>packet_time()</c> method.
    /// </summary>
    private static byte[] PacketTime()
    {
        // Format: "yyyyMMddHHmmssfff" + "0" => 18 chars => 9 pairs, take first 8
        var t = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "0";
        var b = new byte[8];
        for (var i = 0; i < 8; i++)
            b[7 - i] = (byte)int.Parse(t.Substring(i * 2, 2));
        return b;
    }
}
