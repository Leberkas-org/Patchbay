using System.Buffers.Binary;
using System.Text;
using Akka.IO;

namespace Patchbay.Eiscp.Framing;

internal static class EiscpFrame
{
    private static readonly byte[] Magic = "ISCP"u8.ToArray();
    internal const int HeaderSize = 16;
    internal const byte Version = 0x01;
    internal const string DefaultTerminator = "\r\n";
    internal const string UnitType = "1"; // receiver = "1"

    public static EiscpMessage Decode(ByteString frame)
    {
        var bytes = frame.ToArray();

        var dataSize = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(8, 4));
        var body = Encoding.UTF8.GetString(bytes, HeaderSize, dataSize);

        // Strip "!1" prefix (unit type prefix)
        if (body.StartsWith("!"))
        {
            var prefixEnd = body.IndexOf('!') + 1;
            if (prefixEnd < body.Length)
                body = body[(prefixEnd + 1)..]; // skip "!1"
        }

        // Strip terminator(s)
        body = body.TrimEnd('\r', '\n', '\x1a');

        return EiscpMessage.Parse(body);
    }

    public static string DetectTerminator(ByteString frame)
    {
        var bytes = frame.ToArray();
        var dataSize = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(8, 4));
        var bodyEnd = HeaderSize + dataSize - 1;

        if (bodyEnd < HeaderSize)
            return DefaultTerminator;

        if (bytes[bodyEnd] == 0x1a)
            return "\x1a";

        if (bytes[bodyEnd] == '\n' && bodyEnd > HeaderSize && bytes[bodyEnd - 1] == '\r')
            return "\r\n";

        if (bytes[bodyEnd] == '\r')
            return "\r";

        return DefaultTerminator;
    }

    public static ByteString Encode(EiscpMessage msg, string terminator)
    {
        var body = $"!{UnitType}{msg.Code}{msg.Parameter}{terminator}";
        var bodyBytes = Encoding.UTF8.GetBytes(body);
        var dataSize = bodyBytes.Length;

        var frame = new byte[HeaderSize + dataSize];
        Magic.CopyTo(frame, 0);
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(4), HeaderSize);
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(8), dataSize);
        frame[12] = Version;
        // bytes 13-15 reserved (zero)
        bodyBytes.CopyTo(frame, HeaderSize);

        return ByteString.FromBytes(frame);
    }
}
