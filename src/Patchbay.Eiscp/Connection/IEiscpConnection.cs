using System.Threading.Channels;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Events;

namespace Patchbay.Eiscp.Connection;

/// <summary>
/// A connection to one receiver. It connects in the background and reconnects on its own after the connection was
/// lost; commands written meanwhile are sent once it is back.
/// </summary>
public interface IEiscpConnection : IAsyncDisposable
{
    /// <summary>The receiver.</summary>
    EiscpEndpoint Endpoint { get; }

    /// <summary>Commands to send, in order.</summary>
    ChannelWriter<IEiscpCommand> Commands { get; }

    /// <summary>Everything the receiver reports. Completes on dispose; fails when reconnecting gives up.</summary>
    ChannelReader<IEiscpEvent> Events { get; }

    /// <summary>The current connection state.</summary>
    ConnectionState State { get; }

    /// <summary>Every state change; completes after <see cref="ConnectionState.Closed"/>.</summary>
    ChannelReader<ConnectionState> StateChanges { get; }

    /// <summary>Completes once the receiver is connected.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task WaitUntilConnectedAsync(CancellationToken cancellationToken = default);
}
