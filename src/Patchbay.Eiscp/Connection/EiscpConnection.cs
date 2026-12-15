using System.Threading.Channels;
using Akka.Actor;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Events;

namespace Patchbay.Eiscp.Connection;

internal sealed class EiscpConnection : IEiscpConnection
{
    private readonly IActorRef _streamOwner;
    private readonly Channel<IEiscpCommand> _commandChannel;

    public EiscpEndpoint Endpoint { get; }
    public ChannelWriter<IEiscpCommand> Commands => _commandChannel.Writer;
    public ChannelReader<IEiscpEvent> Events { get; }

    internal EiscpConnection(
        EiscpEndpoint endpoint,
        IActorRef streamOwner,
        Channel<IEiscpCommand> commandChannel,
        ChannelReader<IEiscpEvent> eventReader)
    {
        Endpoint = endpoint;
        _streamOwner = streamOwner;
        _commandChannel = commandChannel;
        Events = eventReader;
    }

    public async ValueTask DisposeAsync()
    {
        _commandChannel.Writer.TryComplete();
        await _streamOwner.GracefulStop(TimeSpan.FromSeconds(5));
    }
}
