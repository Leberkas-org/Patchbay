using Akka;
using Akka.IO;
using Akka.Streams.Dsl;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Events;
using Patchbay.Eiscp.Framing;

namespace Patchbay.Eiscp.Connection;

/// <summary>eISCP as a Patchbay protocol: a fresh codec per connection, so the terminator is learned anew each time.</summary>
internal static class EiscpProtocol
{
    public static IProtocol<IEiscpCommand, IEiscpEvent> Create(string? terminatorOverride, bool queryStatusOnConnect) =>
        Protocol.FromCodec(
            () => Codec(terminatorOverride),
            queryStatusOnConnect ? StatusQueries : null);

    private static IEnumerable<IEiscpCommand> StatusQueries() =>
        [new SystemPowerQuery(), new MasterVolumeQuery(), new InputSelectorQuery()];

    private static BidiFlow<IEiscpCommand, ByteString, ByteString, IEiscpEvent, NotUsed> Codec(string? terminatorOverride)
    {
        // The decoder learns the receiver's terminator from its first frame; the encoder uses it from then on
        var terminator = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        var outbound = Flow.Create<IEiscpCommand>()
            .Select(command => new EiscpMessage(command.Code, command.Parameter))
            .Via(EiscpEncoder.Create(terminatorOverride, terminator));

        var inbound = EiscpDecoder.Create(terminator).Select(EiscpEventParser.Parse);

        return BidiFlow.FromFlows(outbound, inbound);
    }
}
