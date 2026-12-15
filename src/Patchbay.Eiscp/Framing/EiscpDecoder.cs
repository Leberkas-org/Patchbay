using Akka;
using Akka.IO;
using Akka.Streams.Dsl;

namespace Patchbay.Eiscp.Framing;

internal static class EiscpDecoder
{
    public static Flow<ByteString, EiscpMessage, NotUsed> Create(
        TaskCompletionSource<string>? terminatorDetected = null)
    {
        var firstFrame = true;

        return Akka.Streams.Dsl.Framing.LengthField(
                fieldLength: 4,
                fieldOffset: 8,
                maximumFrameLength: 65536,
                byteOrder: Akka.IO.ByteOrder.BigEndian,
                computeFrameSize: (_, dataSize) => dataSize + EiscpFrame.HeaderSize)
            .Select(frame =>
            {
                if (!firstFrame || terminatorDetected is null) return EiscpFrame.Decode(frame);
                
                firstFrame = false;
                var detected = EiscpFrame.DetectTerminator(frame);
                terminatorDetected.TrySetResult(detected);

                return EiscpFrame.Decode(frame);
            });
    }
}
