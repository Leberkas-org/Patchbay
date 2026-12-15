using Akka.IO;
using Patchbay.Eiscp.Framing;
using Xunit;

namespace Patchbay.Eiscp.Tests.Framing;

public class EiscpFrameTests
{
    [Fact]
    public void Encode_ProducesValidFrame()
    {
        var msg = new EiscpMessage("MVL", "32");
        var frame = EiscpFrame.Encode(msg, "\r\n");
        var bytes = frame.ToArray();

        // Magic
        Assert.Equal((byte)'I', bytes[0]);
        Assert.Equal((byte)'S', bytes[1]);
        Assert.Equal((byte)'C', bytes[2]);
        Assert.Equal((byte)'P', bytes[3]);

        // Header size = 16 (big-endian)
        Assert.Equal(0, bytes[4]);
        Assert.Equal(0, bytes[5]);
        Assert.Equal(0, bytes[6]);
        Assert.Equal(16, bytes[7]);

        // Version
        Assert.Equal(0x01, bytes[12]);

        // Reserved
        Assert.Equal(0, bytes[13]);
        Assert.Equal(0, bytes[14]);
        Assert.Equal(0, bytes[15]);

        // Body: "!1MVL32\r\n"
        var body = System.Text.Encoding.ASCII.GetString(bytes, 16, bytes.Length - 16);
        Assert.Equal("!1MVL32\r\n", body);
    }

    [Fact]
    public void Encode_DataSizeMatchesBody()
    {
        var msg = new EiscpMessage("PWR", "01");
        var frame = EiscpFrame.Encode(msg, "\r");
        var bytes = frame.ToArray();

        var dataSize = (bytes[8] << 24) | (bytes[9] << 16) | (bytes[10] << 8) | bytes[11];
        var expectedBody = "!1PWR01\r";
        Assert.Equal(expectedBody.Length, dataSize);
    }

    [Fact]
    public void Decode_ParsesValidFrame()
    {
        var original = new EiscpMessage("MVL", "32");
        var frame = EiscpFrame.Encode(original, "\r\n");

        var decoded = EiscpFrame.Decode(frame);

        Assert.Equal("MVL", decoded.Code);
        Assert.Equal("32", decoded.Parameter);
    }

    [Fact]
    public void Decode_HandlesCarriageReturnTerminator()
    {
        var original = new EiscpMessage("PWR", "01");
        var frame = EiscpFrame.Encode(original, "\r");

        var decoded = EiscpFrame.Decode(frame);

        Assert.Equal("PWR", decoded.Code);
        Assert.Equal("01", decoded.Parameter);
    }

    [Fact]
    public void Decode_HandlesSubTerminator()
    {
        var original = new EiscpMessage("AMT", "00");
        var frame = EiscpFrame.Encode(original, "\x1a");

        var decoded = EiscpFrame.Decode(frame);

        Assert.Equal("AMT", decoded.Code);
        Assert.Equal("00", decoded.Parameter);
    }

    [Fact]
    public void Decode_HandlesCrLfTerminator()
    {
        var original = new EiscpMessage("SLI", "10");
        var frame = EiscpFrame.Encode(original, "\r\n");

        var decoded = EiscpFrame.Decode(frame);

        Assert.Equal("SLI", decoded.Code);
        Assert.Equal("10", decoded.Parameter);
    }

    [Fact]
    public void Decode_HandlesQueryParameter()
    {
        var original = new EiscpMessage("MVL", "QSTN");
        var frame = EiscpFrame.Encode(original, "\r\n");

        var decoded = EiscpFrame.Decode(frame);

        Assert.Equal("MVL", decoded.Code);
        Assert.Equal("QSTN", decoded.Parameter);
    }

    [Fact]
    public void DetectTerminator_DetectsCrLf()
    {
        var frame = EiscpFrame.Encode(new EiscpMessage("MVL", "32"), "\r\n");
        Assert.Equal("\r\n", EiscpFrame.DetectTerminator(frame));
    }

    [Fact]
    public void DetectTerminator_DetectsCr()
    {
        var frame = EiscpFrame.Encode(new EiscpMessage("MVL", "32"), "\r");
        Assert.Equal("\r", EiscpFrame.DetectTerminator(frame));
    }

    [Fact]
    public void DetectTerminator_DetectsSub()
    {
        var frame = EiscpFrame.Encode(new EiscpMessage("MVL", "32"), "\x1a");
        Assert.Equal("\x1a", EiscpFrame.DetectTerminator(frame));
    }

    [Fact]
    public void Roundtrip_AllTerminators()
    {
        foreach (var terminator in new[] { "\r", "\r\n", "\x1a" })
        {
            var original = new EiscpMessage("LMD", "STEREO");
            var frame = EiscpFrame.Encode(original, terminator);
            var decoded = EiscpFrame.Decode(frame);

            Assert.Equal(original.Code, decoded.Code);
            Assert.Equal(original.Parameter, decoded.Parameter);
        }
    }
}
