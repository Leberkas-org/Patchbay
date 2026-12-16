using System.Threading.Channels;

namespace Patchbay;

/// <summary>
/// A connection to one device: write commands, read events, watch the state. It connects in the background,
/// reconnects on its own after a lost connection and closes when disposed.
/// </summary>
/// <typeparam name="TCommand">What the caller sends.</typeparam>
/// <typeparam name="TEvent">What the device reports.</typeparam>
public interface IPatchbayConnection<TCommand, TEvent> : IAsyncDisposable
{
    /// <summary>Commands to send, in order. Writing fails once the connection is disposed.</summary>
    ChannelWriter<TCommand> Commands { get; }

    /// <summary>
    /// Decoded events, in the order they arrived. Completes when the connection is disposed, or fails with a
    /// <see cref="PatchbayConnectionException"/> when it gives up. Keep reading it: a full reader holds back the connection.
    /// </summary>
    ChannelReader<TEvent> Events { get; }

    /// <summary>The current state.</summary>
    ConnectionState State { get; }

    /// <summary>
    /// Every state change, starting with the first one after <see cref="ConnectionState.Connecting"/>. Completes after
    /// <see cref="ConnectionState.Closed"/>. Keeps the latest 64 changes when nobody reads it.
    /// </summary>
    ChannelReader<ConnectionState> StateChanges { get; }

    /// <summary>Completes once the state is <see cref="ConnectionState.Connected"/>.</summary>
    /// <exception cref="PatchbayConnectionException">The connection closed before it connected.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled first.</exception>
    Task WaitUntilConnectedAsync(CancellationToken cancellationToken = default);
}
