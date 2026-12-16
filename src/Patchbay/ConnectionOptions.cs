using Servus.Akka.Transport;

namespace Patchbay;

/// <summary>Settings for <see cref="PatchbayConnection.Open{TCommand,TEvent}(Akka.Actor.ActorSystem,string,int,IProtocol{TCommand,TEvent},ConnectionOptions?)"/>.</summary>
public sealed record ConnectionOptions
{
    /// <summary>
    /// The reconnect settings used when nothing else is set: no attempt limit, 250 ms initial delay, 30 s maximum,
    /// commands written while disconnected are held (up to 64) and sent after reconnecting.
    /// </summary>
    public static ReconnectOptions DefaultReconnect { get; } = new()
    {
        InitialDelay = TimeSpan.FromMilliseconds(250),
        MaxDelay = TimeSpan.FromSeconds(30)
    };

    /// <summary>
    /// How to reconnect after a lost connection: delays, attempt limit, and whether commands written while disconnected
    /// are held and sent later (<see cref="ReconnectBufferPolicy.Replay"/>) or dropped. <see cref="DefaultReconnect"/> by default.
    /// </summary>
    public ReconnectOptions Reconnect { get; init; } = DefaultReconnect;

    /// <summary>How long one connect attempt may take. 10 seconds by default.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>When set, a connection without traffic in either direction for this long is dropped and re-established.</summary>
    public TimeSpan? IdleTimeout { get; init; }

    /// <summary>Capacity of the command writer. 64 by default.</summary>
    public int CommandBufferSize { get; init; } = 64;

    /// <summary>Capacity of the event reader. 256 by default.</summary>
    public int EventBufferSize { get; init; } = 256;

    /// <summary>How long disposing waits for the connection to close cleanly before it is cut. 5 seconds by default.</summary>
    public TimeSpan DisposeTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The transport to connect through. <c>null</c> (the default) uses TCP. Tests pass an
    /// in-memory transport here to run without sockets.
    /// </summary>
    public ITransportFactory? Transport { get; init; }
}
