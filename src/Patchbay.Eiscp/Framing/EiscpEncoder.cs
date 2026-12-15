using Akka;
using Akka.IO;
using Akka.Streams.Dsl;

namespace Patchbay.Eiscp.Framing;

internal static class EiscpEncoder
{
    public static Flow<EiscpMessage, ByteString, NotUsed> Create(
        string? terminatorOverride = null,
        TaskCompletionSource<string>? terminatorDetected = null)
    {
        return Flow.Create<EiscpMessage>()
            .Select(msg =>
            {
                var terminator = terminatorOverride
                                 ?? (terminatorDetected?.Task is { IsCompleted: true }
                                     ? terminatorDetected.Task.Result
                                     : EiscpFrame.DefaultTerminator);

                return EiscpFrame.Encode(msg, terminator);
            });
    }
}
