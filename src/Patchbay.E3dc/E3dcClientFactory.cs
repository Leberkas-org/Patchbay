using System.Threading.Channels;
using Akka.Actor;
using Patchbay.E3dc.Connection;
using Patchbay.E3dc.Messages;

namespace Patchbay.E3dc;

/// <summary>Opens connections to E3DC home batteries.</summary>
/// <param name="system">The actor system that runs the connections.</param>
public sealed class E3dcClientFactory(ActorSystem system)
{
    /// <summary>The RSCP port of an E3DC.</summary>
    public const int DefaultPort = 5033;

    /// <summary>
    /// Opens a connection to the E3DC at <paramref name="host"/>. Returns at once; connecting and logging in happen in the
    /// background, and requests sent meanwhile go out once logged in.
    /// </summary>
    /// <param name="host">Host name or IP address of the E3DC.</param>
    /// <param name="options">Login, RSCP key and connection settings.</param>
    /// <param name="port">The RSCP port; <see cref="DefaultPort"/> by default.</param>
    public IE3dcConnection Connect(string host, E3dcConnectionOptions options, int port = DefaultPort)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(options);

        var connection = PatchbayConnection.Open(system, host, port, E3dcProtocol.Create(options, TimeProvider.System), options.Connection);
        return new E3dcConnection(connection, options);
    }

    private sealed class E3dcConnection : IE3dcConnection
    {
        private readonly PatchbayConnection<RscpOutbound, RscpInbound> _connection;
        private readonly RequestTracker<uint, RscpOutbound, RscpInbound> _tracker;
        private readonly KeySequence<uint> _keys = new(max: E3dcProtocol.ConnectKey - 1);
        private readonly Channel<RscpDataResponse> _events = Channel.CreateBounded<RscpDataResponse>(
            new BoundedChannelOptions(64) { FullMode = BoundedChannelFullMode.DropOldest, SingleWriter = true });

        public E3dcConnection(PatchbayConnection<RscpOutbound, RscpInbound> connection, E3dcConnectionOptions options)
        {
            _connection = connection;
            _tracker = new RequestTracker<uint, RscpOutbound, RscpInbound>(
                connection, request => request.Key, answer => answer.Key, options.RequestTimeout);
            _ = PumpEventsAsync();
        }

        public string Endpoint => _connection.Endpoint;

        public ConnectionState State => _connection.State;

        public ChannelReader<ConnectionState> StateChanges => _tracker.StateChanges;

        public ChannelReader<RscpDataResponse> Events => _events.Reader;

        public Task WaitUntilConnectedAsync(CancellationToken cancellationToken = default) =>
            _connection.WaitUntilConnectedAsync(cancellationToken);

        public async Task<RscpDataResponse> SendAsync(IRscpCommand command, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(command);
            var request = new RscpOutbound(_keys.Next(_tracker.IsPending), command.BuildItems());
            var answer = await _tracker.SendAsync(request, timeout, cancellationToken).ConfigureAwait(false);
            return answer.Response;
        }

        public IPoll<RscpDataResponse> Poll(TimeSpan interval, IRscpCommand request, PollOptions? options = null)
        {
            ArgumentNullException.ThrowIfNull(request);
            return _connection.Poll(interval, ct => SendAsync(request, cancellationToken: ct), options);
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();

        private async Task PumpEventsAsync()
        {
            try
            {
                await foreach (var answer in _tracker.Events.ReadAllAsync().ConfigureAwait(false))
                {
                    _events.Writer.TryWrite(answer.Response);
                }

                _events.Writer.TryComplete();
            }
            catch (Exception error)
            {
                _events.Writer.TryComplete(error);
            }
        }
    }
}
