using System.Buffers.Binary;
using Patchbay.E3dc.Protocol;

namespace Patchbay.E3dc.Connection;

/// <summary>
/// Turns the encrypted byte stream of one connection into frames. Bytes are decrypted in 32-byte blocks as they arrive
/// (the cipher chains across frames), and a frame is cut once its padded length is complete.
/// </summary>
internal sealed class RscpFrameReader(RscpCrypt crypt)
{
    private const int BlockSize = 32;
    private readonly List<byte> _cipher = [];
    private readonly List<byte> _plain = [];

    /// <summary>Adds received bytes and returns every frame they complete.</summary>
    /// <exception cref="InvalidDataException">A frame has a wrong magic value or CRC32.</exception>
    public IReadOnlyList<RscpFrame> Feed(ReadOnlySpan<byte> data)
    {
        _cipher.AddRange(data);
        var whole = _cipher.Count / BlockSize * BlockSize;
        if (whole > 0)
        {
            var blocks = _cipher.GetRange(0, whole).ToArray();
            _cipher.RemoveRange(0, whole);
            _plain.AddRange(crypt.Decrypt(blocks));
        }

        var frames = new List<RscpFrame>();
        while (_plain.Count >= RscpFrame.HeaderSize)
        {
            var header = _plain.GetRange(0, RscpFrame.HeaderSize).ToArray();
            var magic = BinaryPrimitives.ReadUInt16LittleEndian(header);
            if (magic != RscpFrame.Magic)
            {
                throw new InvalidDataException($"Invalid RSCP magic: 0x{magic:X4}");
            }

            var control = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(2));
            var hasCrc = ((control >> 12) & 1) == 1;
            var dataLength = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(16));
            var frameSize = RscpFrame.HeaderSize + dataLength + (hasCrc ? 4 : 0);
            var paddedSize = (frameSize + BlockSize - 1) / BlockSize * BlockSize;
            if (_plain.Count < paddedSize)
            {
                break;
            }

            var frame = _plain.GetRange(0, frameSize).ToArray();
            _plain.RemoveRange(0, paddedSize);
            frames.Add(RscpFrame.Parse(frame));
        }

        return frames;
    }
}
