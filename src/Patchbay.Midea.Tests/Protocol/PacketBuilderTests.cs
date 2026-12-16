namespace Patchbay.Midea.Tests.Protocol;

using System.Buffers.Binary;
using System.Security.Cryptography;
using Patchbay.Midea.Protocol;
using Xunit;

public sealed class PacketBuilderTests
{
    // Salt matches V3Security's internal salt (used by Encode32Data)
    private static readonly byte[] Salt = Convert.FromHexString(
        "78686469776a6e6368656b6434643531326368646a783564386534633339344432443753");

    // AES key matches V3Security's internal AesKey
    private static readonly byte[] AesKey =
        Convert.FromHexString("6a92ef406bad2f0359baad994171ea6d");

    // ── Build: header magic bytes ──────────────────────────────────────

    [Fact]
    public void Build_starts_with_5A5A_magic()
    {
        var packet = PacketBuilder.Build(0x12345678ABCDUL, new byte[] { 0xAA, 0x0A }, 1);

        Assert.Equal(0x5A, packet[0]);
        Assert.Equal(0x5A, packet[1]);
    }

    [Fact]
    public void Build_bytes_2_3_are_message_type_01_11()
    {
        var packet = PacketBuilder.Build(1UL, new byte[] { 0x01 }, 0);

        Assert.Equal(0x01, packet[2]);
        Assert.Equal(0x11, packet[3]);
    }

    [Fact]
    public void Build_byte_6_is_0x20()
    {
        var packet = PacketBuilder.Build(1UL, new byte[] { 0x01 }, 0);

        Assert.Equal(0x20, packet[6]);
    }

    [Fact]
    public void Build_byte_7_is_0x00()
    {
        var packet = PacketBuilder.Build(1UL, new byte[] { 0x01 }, 0);

        Assert.Equal(0x00, packet[7]);
    }

    // ── Build: length field ────────────────────────────────────────────

    [Fact]
    public void Build_length_field_equals_total_packet_size_including_md5()
    {
        var command = new byte[] { 0xAA, 0x0A, 0xAC, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x03 };
        var packet = PacketBuilder.Build(12345678UL, command, 7);

        var lengthField = BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(4));
        // Total packet length = packet.Length (which already includes the 16-byte MD5)
        Assert.Equal((ushort)packet.Length, lengthField);
    }

    [Fact]
    public void Build_length_field_is_little_endian()
    {
        var command = new byte[] { 0x01, 0x02 };
        var packet = PacketBuilder.Build(1UL, command, 1);

        // Manually re-read as little-endian and verify it matches total length
        var lo = packet[4];
        var hi = packet[5];
        var length = (ushort)(lo | (hi << 8));
        Assert.Equal((ushort)packet.Length, length);
    }

    // ── Build: messageId field ─────────────────────────────────────────

    [Fact]
    public void Build_message_id_at_offset_8_little_endian()
    {
        uint messageId = 0xDEADBEEF;
        var packet = PacketBuilder.Build(1UL, new byte[] { 0x01 }, messageId);

        var actual = BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(8));
        Assert.Equal(messageId, actual);
    }

    [Fact]
    public void Build_message_id_zero()
    {
        var packet = PacketBuilder.Build(1UL, new byte[] { 0x01 }, 0);

        var actual = BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(8));
        Assert.Equal(0u, actual);
    }

    // ── Build: timestamp ───────────────────────────────────────────────

    [Fact]
    public void Build_timestamp_at_offset_12_is_8_bytes()
    {
        // We can't predict the exact timestamp, but we can verify it's non-zero
        // (assuming current time is past year 2000) and occupies bytes 12..20
        var packet = PacketBuilder.Build(1UL, new byte[] { 0x01 }, 0);

        // At least one byte in the timestamp range should be non-zero
        var timestamp = packet[12..20];
        Assert.True(timestamp.Any(b => b != 0), "Timestamp bytes should not all be zero");
    }

    // ── Build: device ID field ─────────────────────────────────────────

    [Fact]
    public void Build_device_id_at_offset_20_little_endian()
    {
        ulong deviceId = 0x0102030405060708UL;
        var packet = PacketBuilder.Build(deviceId, new byte[] { 0x01 }, 0);

        var actual = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(20));
        Assert.Equal(deviceId, actual);
    }

    [Fact]
    public void Build_device_id_zero()
    {
        var packet = PacketBuilder.Build(0UL, new byte[] { 0x01 }, 0);

        var actual = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(20));
        Assert.Equal(0UL, actual);
    }

    // ── Build: header size and structure ──────────────────────────────

    [Fact]
    public void Build_header_is_40_bytes_before_encrypted_body()
    {
        var command = new byte[] { 0x01, 0x02, 0x03 };

        // Encrypt the command manually to predict the encrypted length
        using var aes = Aes.Create();
        aes.Key = AesKey;
        var encrypted = aes.EncryptEcb(command, PaddingMode.PKCS7);

        var packet = PacketBuilder.Build(1UL, command, 0);

        // packet = 40 header + encrypted + 16 md5
        Assert.Equal(40 + encrypted.Length + 16, packet.Length);
    }

    [Fact]
    public void Build_reserved_bytes_28_to_40_are_zero()
    {
        var packet = PacketBuilder.Build(1UL, new byte[] { 0x01 }, 0);

        for (int i = 28; i < 40; i++)
            Assert.Equal(0x00, packet[i]);
    }

    // ── Build: encrypted body ─────────────────────────────────────────

    [Fact]
    public void Build_body_is_aes_ecb_encrypted_command()
    {
        var command = new byte[] { 0xAA, 0x0C, 0xAC, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x03, 0x41, 0x81 };

        using var aes = Aes.Create();
        aes.Key = AesKey;
        var expectedEncrypted = aes.EncryptEcb(command, PaddingMode.PKCS7);

        var packet = PacketBuilder.Build(1UL, command, 0);

        // Encrypted body is at offset 40, ends at packet.Length - 16 (before MD5)
        var actualEncrypted = packet[40..^16];
        Assert.Equal(expectedEncrypted, actualEncrypted);
    }

    // ── Build: MD5 checksum ────────────────────────────────────────────

    [Fact]
    public void Build_appends_16_byte_md5_at_end()
    {
        var command = new byte[] { 0x01, 0x02 };
        var packet = PacketBuilder.Build(1UL, command, 0);

        // Total size must be >= 56 (40 header + at least 1 block encrypted + 16 MD5)
        Assert.True(packet.Length >= 56);

        // Verify the last 16 bytes are MD5(packet_without_md5 + salt)
        var packetWithoutMd5 = packet[..^16];
        var expectedMd5 = MD5.HashData([.. packetWithoutMd5, .. Salt]);
        var actualMd5 = packet[^16..];
        Assert.Equal(expectedMd5, actualMd5);
    }

    [Fact]
    public void Build_md5_checksum_is_16_bytes()
    {
        var command = new byte[] { 0x01 };
        var packet = PacketBuilder.Build(1UL, command, 0);

        // Last 16 bytes should be a valid MD5 hash
        var md5 = packet[^16..];
        Assert.Equal(16, md5.Length);
    }

    // ── Parse: basic validation ────────────────────────────────────────

    [Fact]
    public void Parse_returns_null_for_too_short_packet()
    {
        var tooShort = new byte[55]; // minimum is 56

        var result = PacketBuilder.Parse(tooShort);

        Assert.Null(result);
    }

    [Fact]
    public void Parse_returns_null_for_packet_exactly_55_bytes()
    {
        var packet = new byte[55];
        packet[0] = 0x5A;
        packet[1] = 0x5A;

        var result = PacketBuilder.Parse(packet);

        Assert.Null(result);
    }

    [Fact]
    public void Parse_returns_null_when_magic_bytes_wrong()
    {
        var packet = new byte[56];
        packet[0] = 0xAA; // wrong magic
        packet[1] = 0x5A;

        var result = PacketBuilder.Parse(packet);

        Assert.Null(result);
    }

    [Fact]
    public void Parse_returns_null_when_both_magic_bytes_wrong()
    {
        var packet = new byte[56];
        packet[0] = 0x00;
        packet[1] = 0x00;

        var result = PacketBuilder.Parse(packet);

        Assert.Null(result);
    }

    [Fact]
    public void Parse_returns_null_when_encrypted_body_empty()
    {
        // Packet with exactly 56 bytes = 40 header + 0 body + 16 MD5
        // This means encrypted.Length == 0, which should return null
        var packet = new byte[56];
        packet[0] = 0x5A;
        packet[1] = 0x5A;

        var result = PacketBuilder.Parse(packet);

        Assert.Null(result);
    }

    // ── Parse + Build: roundtrip ───────────────────────────────────────

    [Fact]
    public void Parse_roundtrip_returns_original_command()
    {
        var command = new byte[] { 0xAA, 0x0A, 0xAC, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x03 };
        ulong deviceId = 0xABCDEF0123456789UL;
        uint messageId = 42;

        var built = PacketBuilder.Build(deviceId, command, messageId);
        var parsed = PacketBuilder.Parse(built);

        Assert.NotNull(parsed);
        Assert.Equal(command, parsed.Value.payload);
    }

    [Fact]
    public void Parse_roundtrip_returns_correct_message_id()
    {
        var command = new byte[] { 0x01, 0x02, 0x03 };
        uint messageId = 0xCAFEBABE;

        var built = PacketBuilder.Build(1UL, command, messageId);
        var parsed = PacketBuilder.Parse(built);

        Assert.NotNull(parsed);
        Assert.Equal(messageId, parsed.Value.messageId);
    }

    [Fact]
    public void Parse_roundtrip_with_message_id_zero()
    {
        var command = new byte[] { 0xFF, 0xFE, 0xFD };
        uint messageId = 0;

        var built = PacketBuilder.Build(0UL, command, messageId);
        var parsed = PacketBuilder.Parse(built);

        Assert.NotNull(parsed);
        Assert.Equal(messageId, parsed.Value.messageId);
        Assert.Equal(command, parsed.Value.payload);
    }

    [Fact]
    public void Parse_roundtrip_with_large_command()
    {
        // Simulate a realistic 0xAA command (32 bytes)
        var command = new byte[32];
        for (int i = 0; i < 32; i++) command[i] = (byte)(i + 1);
        uint messageId = 99999;

        var built = PacketBuilder.Build(987654321UL, command, messageId);
        var parsed = PacketBuilder.Parse(built);

        Assert.NotNull(parsed);
        Assert.Equal(messageId, parsed.Value.messageId);
        Assert.Equal(command, parsed.Value.payload);
    }

    [Fact]
    public void Parse_multiple_builds_with_different_message_ids()
    {
        var command = new byte[] { 0x01, 0x02 };

        for (uint id = 0; id < 5; id++)
        {
            var built = PacketBuilder.Build(1UL, command, id);
            var parsed = PacketBuilder.Parse(built);

            Assert.NotNull(parsed);
            Assert.Equal(id, parsed.Value.messageId);
            Assert.Equal(command, parsed.Value.payload);
        }
    }
}
