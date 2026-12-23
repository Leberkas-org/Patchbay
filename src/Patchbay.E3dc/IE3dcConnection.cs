using System.Threading.Channels;
using Patchbay.E3dc.Messages;

namespace Patchbay.E3dc;

/// <summary>
/// A connection to one E3DC. It connects and logs in in the background, reconnects on its own after a lost connection
/// and closes when disposed.
/// </summary>
public interface IE3dcConnection : IAsyncDisposable
{
    /// <summary>The device endpoint, as <c>host:port</c>.</summary>
    string Endpoint { get; }

    /// <summary>The current state.</summary>
    ConnectionState State { get; }

    /// <summary>Every state change. Keeps the latest 64 when nobody reads it.</summary>
    ChannelReader<ConnectionState> StateChanges { get; }

    /// <summary>
    /// Frames nobody waited for, mostly the answers to <see cref="E3dcConnectionOptions.ConnectReads"/>. Keeps the latest
    /// 64 when nobody reads it. Completes when the connection closes, or fails with a <see cref="PatchbayConnectionException"/>
    /// when it gives up, or when the login is rejected (<see cref="E3dcAuthenticationException"/> as inner exception) or a
    /// frame fails its checks (<see cref="E3dcProtocolException"/>).
    /// </summary>
    ChannelReader<RscpDataResponse> Events { get; }

    /// <summary>Completes once the connection to the device is up. Requests sent before the login finished wait for it.</summary>
    Task WaitUntilConnectedAsync(CancellationToken cancellationToken = default);

    /// <summary>Sends <paramref name="command"/> as one frame and waits for the device's answer.</summary>
    /// <param name="command">The request, usually an <see cref="RscpRequest"/>.</param>
    /// <param name="timeout">How long to wait; <see cref="E3dcConnectionOptions.RequestTimeout"/> when <c>null</c>.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <exception cref="TimeoutException">No answer came in time.</exception>
    /// <exception cref="ConnectionLostException">The connection was lost before the answer came.</exception>
    Task<RscpDataResponse> SendAsync(IRscpCommand command, TimeSpan? timeout = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends <paramref name="request"/> every <paramref name="interval"/> while connected and delivers each answer on the
    /// poll's own reader. See <see cref="PollingExtensions.Poll{TCommand,TEvent,T}"/> for how a poll behaves.
    /// </summary>
    /// <param name="interval">Time between two requests.</param>
    /// <param name="request">The request to send.</param>
    /// <param name="options">Buffer settings; defaults when <c>null</c>.</param>
    /// <returns>The running poll. Dispose it to stop polling.</returns>
    IPoll<RscpDataResponse> Poll(TimeSpan interval, IRscpCommand request, PollOptions? options = null);
}
