using System.Threading.Channels;
using Akka;
using Akka.Actor;
using Akka.IO;
using Akka.Streams;
using Akka.Streams.Dsl;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Events;
using Patchbay.Eiscp.Framing;

namespace Patchbay.Eiscp.Connection;

internal sealed class StreamOwnerActor : ReceiveActor
{
    public static Props Props(
        EiscpEndpoint endpoint,
        ChannelReader<IEiscpCommand> commandReader,
        ChannelWriter<IEiscpEvent> eventWriter) =>
        Akka.Actor.Props.Create(() => new StreamOwnerActor(endpoint, commandReader, eventWriter));

    public StreamOwnerActor(
        EiscpEndpoint endpoint,
        ChannelReader<IEiscpCommand> commandReader,
        ChannelWriter<IEiscpEvent> eventWriter)
    {
        var terminatorTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        var decoder = EiscpDecoder.Create(terminatorTcs);
        var encoder = EiscpEncoder.Create(endpoint.TerminatorOverride, terminatorTcs);

        var tcpFlow = Context.System.TcpStream().OutgoingConnection(
            endpoint.Address.ToString(), endpoint.Port);

        var outbound = Flow.Create<IEiscpCommand>()
            .Select(cmd => new EiscpMessage(cmd.Code, cmd.Parameter))
            .Via(encoder);

        var inbound = decoder.Select(EiscpEventParser.Parse);

        var codec = BidiFlow.FromFlowsMat(outbound, inbound, Keep.None);
        var protocolFlow = codec.Join(tcpFlow);

        ChannelSource.FromReader(commandReader)
            .Via(protocolFlow)
            .RunWith(ChannelSink.FromWriter<IEiscpEvent>(eventWriter, isOwner: true), Context.Materializer());
    }
}
