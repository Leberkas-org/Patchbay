using System.Threading.Channels;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Events;

namespace Patchbay.Eiscp.Connection;

public interface IEiscpConnection : IAsyncDisposable
{
    EiscpEndpoint Endpoint { get; }

    ChannelWriter<IEiscpCommand> Commands { get; }

    ChannelReader<IEiscpEvent> Events { get; }
}
