using System.Net;
using System.Threading.Channels;
using Akka;
using Akka.Actor;
using Akka.Streams;
using Akka.Streams.Dsl;
using Patchbay.Internal;
using Servus.Akka.Transport;

namespace Patchbay;

/// <summary>Opens connections to devices.</summary>
public static class PatchbayConnection
{
    /// <summary>
    /// Opens a connection to <paramref name="host"/>:<paramref name="port"/> speaking <paramref name="protocol"/>.
    /// Returns at once; the connection is made in the background and re-made after it is lost.
    /// Commands written before it is connected are held and sent once it is.
    /// </summary>
    /// <param name="system">The actor system that runs the connection's stream.</param>
    /// <param name="host">Host name or IP address of the device.</param>
    /// <param name="port">TCP port of the device.</param>
    /// <param name="protocol">How commands and events map to bytes; see <see cref="Protocol"/>.</param>
    /// <param name="options">Reconnect, buffer and timeout settings; defaults when <c>null</c>.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    public static PatchbayConnection<TCommand, TEvent> Open<TCommand, TEvent>(
        ActorSystem system,
        string host,
        int port,
        IProtocol<TCommand, TEvent> protocol,
        ConnectionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);
        ArgumentNullException.ThrowIfNull(protocol);

        return new PatchbayConnection<TCommand, TEvent>(system, host, port, protocol, options ?? new ConnectionOptions());
    }

    /// <summary>Opens a connection to an <see cref="IPEndPoint"/> or <see cref="DnsEndPoint"/>.</summary>
    /// <inheritdoc cref="Open{TCommand,TEvent}(ActorSystem,string,int,IProtocol{TCommand,TEvent},ConnectionOptions?)"/>
    /// <param name="system">The actor system that runs the connection's stream.</param>
    /// <param name="endpoint">The device endpoint.</param>
    /// <param name="protocol">How commands and events map to bytes; see <see cref="Protocol"/>.</param>
    /// <param name="options">Reconnect, buffer and timeout settings; defaults when <c>null</c>.</param>
    public static PatchbayConnection<TCommand, TEvent> Open<TCommand, TEvent>(
        ActorSystem system,
        EndPoint endpoint,
        IProtocol<TCommand, TEvent> protocol,
        ConnectionOptions? options = null) => endpoint switch
    {
        IPEndPoint ip => Open(system, ip.Address.ToString(), ip.Port, protocol, options),
        DnsEndPoint dns => Open(system, dns.Host, dns.Port, protocol, options),
        null => throw new ArgumentNullException(nameof(endpoint)),
        _ => throw new ArgumentException($"Unsupported endpoint type {endpoint.GetType().Name}.", nameof(endpoint))
    };
}

/// <summary>
/// A connection to one device, run as a single Akka.Streams graph on the caller's actor system:
/// command reader → connection stage → protocol → reconnecting transport → protocol → connection stage → event writer.
/// Create one with <see cref="PatchbayConnection.Open{TCommand,TEvent}(ActorSystem,string,int,IProtocol{TCommand,TEvent},ConnectionOptions?)"/>.
/// </summary>
/// <typeparam name="TCommand">What the caller sends.</typeparam>
/// <typeparam name="TEvent">What the device reports.</typeparam>
public sealed class PatchbayConnection<TCommand, TEvent> : IPatchbayConnection<TCommand, TEvent>
{
    private readonly Channel<TCommand> _commands;
    private readonly ConnectionStatus _status;
    private readonly UniqueKillSwitch _killSwitch;
    private readonly TimeSpan _disposeTimeout;
    private int _disposed;

    internal PatchbayConnection(
        ActorSystem system,
        string host,
        int port,
        IProtocol<TCommand, TEvent> protocol,
        ConnectionOptions options)
    {
        Endpoint = $"{host}:{port}";
        _disposeTimeout = options.DisposeTimeout;
        _status = new ConnectionStatus(Endpoint);
        _commands = Channel.CreateBounded<TCommand>(new BoundedChannelOptions(options.CommandBufferSize) { SingleReader = true });
        var events = Channel.CreateBounded<TEvent>(new BoundedChannelOptions(options.EventBufferSize) { SingleWriter = true });
        Events = events.Reader;

        var transport = ReconnectingTransport.Wrap(options.Transport ?? new TcpTransport(system), options.Reconnect);
        var connect = new ConnectTransport(new TcpTransportOptions
        {
            Host = host,
            Port = port,
            ConnectTimeout = options.ConnectTimeout,
            IdleTimeout = options.IdleTimeout
        });

        (_killSwitch, Completion) = ChannelSource.FromReader(_commands.Reader)
            .Via(Graph(protocol, transport, connect, options.Reconnect, _status))
            .ViaMaterialized(KillSwitches.Single<TEvent>(), Keep.Right)
            .WatchTermination(Keep.Both)
            .To(ChannelSink.FromWriter(events.Writer, isOwner: true))
            .Run(system);
    }

    /// <summary>The device endpoint, as <c>host:port</c>.</summary>
    public string Endpoint { get; }

    /// <inheritdoc />
    public ChannelWriter<TCommand> Commands => _commands.Writer;

    /// <inheritdoc />
    public ChannelReader<TEvent> Events { get; }

    /// <inheritdoc />
    public ConnectionState State => _status.State;

    /// <inheritdoc />
    public ChannelReader<ConnectionState> StateChanges => _status.Changes;

    /// <summary>Completes when the connection's stream has stopped.</summary>
    internal Task Completion { get; }

    /// <summary>Completes when the state becomes <see cref="ConnectionState.Closed"/>.</summary>
    internal Task Closed => _status.Closed;

    /// <summary>Commands written but not yet taken by the stream.</summary>
    internal int QueuedCommands => _commands.Reader.Count;

    /// <inheritdoc />
    public Task WaitUntilConnectedAsync(CancellationToken cancellationToken = default) =>
        _status.WaitUntilConnectedAsync(cancellationToken);

    /// <summary>
    /// Stops reconnecting, closes the connection, completes <see cref="Events"/> and moves to
    /// <see cref="ConnectionState.Closed"/>. Commands not sent yet are discarded.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _commands.Writer.TryComplete();
            if (!await Finishes(Completion, _disposeTimeout).ConfigureAwait(false))
            {
                _killSwitch.Shutdown(); // the protocol did not finish on its own: cut the stream
            }
        }

        await Finishes(Completion, _disposeTimeout).ConfigureAwait(false);
        _status.Set(ConnectionState.Closed);
    }

    private static async Task<bool> Finishes(Task task, TimeSpan timeout)
    {
        try
        {
            await task.WaitAsync(timeout).ConfigureAwait(false);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
        catch
        {
            return true; // failed is finished too; the failure is reported through Events
        }
    }

    /// <summary>
    /// connection stage ⇄ protocol ⇄ transport. The transport's inbound side is split: everything goes to the
    /// protocol, lifecycle messages also go straight to the connection stage, which needs them for state and
    /// command holding even when the protocol swallows them.
    /// </summary>
    private static Flow<TCommand, TEvent, NotUsed> Graph(
        IProtocol<TCommand, TEvent> protocol,
        ITransportFactory transport,
        ConnectTransport connect,
        ReconnectOptions reconnect,
        ConnectionStatus status) =>
        Flow.FromGraph(GraphDsl.Create(b =>
        {
            var connection = b.Add(BidiFlow.FromGraph(new ConnectionStage<TCommand, TEvent>(protocol, reconnect, status)));
            var codec = b.Add(protocol.CreateStage());
            var link = b.Add(transport.Create());
            var connectFirst = b.Add(new Concat<ITransportOutbound, ITransportOutbound>(2));
            var split = b.Add(new Broadcast<ITransportInbound>(2));
            var merge = b.Add(new Merge<Signal<TEvent>>(2));
            var lifecycle = b.Add(Flow.Create<ITransportInbound>()
                .Where(message => message is not TransportData)
                .Select(Signal<TEvent>.FromLifecycle));
            var events = b.Add(Flow.Create<TEvent>().Select(Signal<TEvent>.FromEvent));
            var initialConnect = b.Add(Source.Single<ITransportOutbound>(connect));

            b.From(connection.Outlet1).To(codec.Inlet1);
            b.From(initialConnect).To(connectFirst.In(0));
            b.From(codec.Outlet1).To(connectFirst.In(1));
            b.From(connectFirst.Out).To(link.Inlet);
            b.From(link.Outlet).To(split.In);
            b.From(split.Out(0)).To(codec.Inlet2);
            b.From(split.Out(1)).To(lifecycle.Inlet);
            b.From(lifecycle.Outlet).To(merge.In(0));
            b.From(codec.Outlet2).To(events.Inlet);
            b.From(events.Outlet).To(merge.In(1));
            b.From(merge.Out).To(connection.Inlet2);

            return new FlowShape<TCommand, TEvent>(connection.Inlet1, connection.Outlet2);
        }));
}
