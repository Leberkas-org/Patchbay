using System.Threading.Channels;
using Akka.Actor;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Discovery;
using Patchbay.Eiscp.Events;
using Servus.Akka.Transport;

namespace Patchbay.Eiscp.Connection;

public sealed class EiscpClientFactory : IEiscpClientFactory
{
    private readonly ActorSystem _system;
    private readonly ITransportFactory? _transport;

    public EiscpClientFactory(ActorSystem system)
    {
        _system = system;
    }

    /// <summary>For tests: connects through <paramref name="transport"/> instead of TCP.</summary>
    internal EiscpClientFactory(ActorSystem system, ITransportFactory transport)
    {
        _system = system;
        _transport = transport;
    }

    public Task<IReadOnlyList<EiscpEndpoint>> DiscoverAsync(
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        return EiscpDiscovery.DiscoverAsync(timeout, ct);
    }

    public IEiscpConnection Connect(EiscpEndpoint endpoint) => Connect(endpoint, new EiscpConnectionOptions());

    public IEiscpConnection Connect(EiscpEndpoint endpoint, EiscpConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(options);

        var connectionOptions = _transport is null
            ? options.Connection
            : options.Connection with { Transport = _transport };

        var connection = PatchbayConnection.Open(
            _system,
            endpoint.Address.ToString(),
            endpoint.Port,
            EiscpProtocol.Create(endpoint.TerminatorOverride, options.QueryStatusOnConnect),
            connectionOptions);

        return new Connection(endpoint, connection);
    }

    private sealed class Connection(EiscpEndpoint endpoint, IPatchbayConnection<IEiscpCommand, IEiscpEvent> inner)
        : IEiscpConnection
    {
        public EiscpEndpoint Endpoint { get; } = endpoint;
        public ChannelWriter<IEiscpCommand> Commands => inner.Commands;
        public ChannelReader<IEiscpEvent> Events => inner.Events;
        public ConnectionState State => inner.State;
        public ChannelReader<ConnectionState> StateChanges => inner.StateChanges;

        public Task WaitUntilConnectedAsync(CancellationToken cancellationToken = default) =>
            inner.WaitUntilConnectedAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
