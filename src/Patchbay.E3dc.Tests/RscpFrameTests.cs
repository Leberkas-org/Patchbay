using System.Buffers.Binary;
using Patchbay.E3dc.Protocol;
using Xunit;

namespace Patchbay.E3dc.Tests;

public class RscpFrameTests
{
    [Fact]
    public void Roundtrip_frame_with_single_item()
    {
        var item = new RscpDataItem(0x01000001, RscpDataType.None, Array.Empty<byte>());
        var frame = new RscpFrame(DateTimeOffset.UtcNow, [item]);
        var bytes = frame.ToBytes();
        var parsed = RscpFrame.Parse(bytes);

        Assert.Single(parsed.Items);
        Assert.Equal(0x01000001u, parsed.Items[0].Tag);
    }

    [Fact]
    public void Frame_starts_with_magic_bytes_E3_DC()
    {
        var frame = new RscpFrame(DateTimeOffset.UtcNow, []);
        var bytes = frame.ToBytes();
        Assert.Equal(0xE3, bytes[0]);
        Assert.Equal(0xDC, bytes[1]);
        Assert.Equal(0xDCE3, BinaryPrimitives.ReadUInt16LittleEndian(bytes));
    }

    [Fact]
    public void Frame_control_has_version_1_at_bits_8_11_and_crc_at_bit_12()
    {
        var frame = new RscpFrame(DateTimeOffset.UtcNow, []);
        var bytes = frame.ToBytes();
        var ctrl = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(2));
        Assert.Equal(0x01, ((ctrl >> 8) & 0x0F));
        Assert.Equal(1, ((ctrl >> 12) & 0x01));
    }

    [Fact]
    public void Frame_has_correct_header_size()
    {
        Assert.Equal(18, RscpFrame.HeaderSize);
    }

    [Fact]
    public void Frame_preserves_timestamp()
    {
        var ts = new DateTimeOffset(2024, 6, 15, 12, 0, 0, TimeSpan.Zero);
        var frame = new RscpFrame(ts, []);
        var bytes = frame.ToBytes();
        var parsed = RscpFrame.Parse(bytes);
        Assert.Equal(ts.ToUnixTimeSeconds(), parsed.Timestamp.ToUnixTimeSeconds());
    }

    [Fact]
    public void Frame_with_CRC_validates_on_parse()
    {
        var item = new RscpDataItem(0x01000001, RscpDataType.Int32, BitConverter.GetBytes(42));
        var frame = new RscpFrame(DateTimeOffset.UtcNow, [item]);
        var bytes = frame.ToBytes();
        bytes[20] ^= 0xFF;
        Action act = () => RscpFrame.Parse(bytes);
        Assert.Contains("CRC", Assert.Throws<InvalidDataException>(act).Message);
    }

    [Fact]
    public void Roundtrip_frame_with_multiple_items()
    {
        var items = new[]
        {
            new RscpDataItem(0x01000001, RscpDataType.None, Array.Empty<byte>()),
            new RscpDataItem(0x01000002, RscpDataType.None, Array.Empty<byte>()),
            new RscpDataItem(0x01000003, RscpDataType.Int32, BitConverter.GetBytes(99)),
        };
        var frame = new RscpFrame(DateTimeOffset.UtcNow, items);
        var bytes = frame.ToBytes();
        var parsed = RscpFrame.Parse(bytes);

        Assert.Equal(3, parsed.Items.Count());
        Assert.Equal(99, BitConverter.ToInt32(parsed.Items[2].Value.Span));
    }
}
