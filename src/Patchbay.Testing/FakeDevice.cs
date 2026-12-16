using System.Text;
using System.Threading.Channels;
using Akka.Actor;
using Akka.IO;
using Servus.Akka.Transport;

namespace Patchbay.Testing;

/// <summary>
/// An in-memory device for protocol tests: no sockets, the test decides when the device accepts, refuses or drops
/// the connection and what it sends. Built on <see cref="FakeTransport"/>.
/// </summary>
/// <example>
/// <code>
/// var device = new FakeDevice();
/// device.Accept();
/// await using var connection = device.Open(system, MyProtocol.Create());
/// await connection.Commands.WriteAsync(new PowerOn());
/// var sent = await device.ReceiveAsync();   // the encoded bytes
/// device.Send("PWR01\r");                  // appears as a decoded event
/// </code>
/// </example>
public sealed class FakeDevice
{
    private readonly FakeTransport _transport = new();
    private readonly Channel<ByteString> _received = Channel.CreateUnbounded<ByteString>();
    private readonly Channel<TransportOptions> _connectAttempts = Channel.CreateUnbounded<TransportOptions>();

    /// <summary>Creates a device that does not accept anything until told to.</summary>
    public FakeDevice()
    {
        _ = PumpAsync();
    }

    /// <summary>The transport to pass as <see cref="ConnectionOptions.Transport"/>.</summary>
    public ITransportFactory Transport => _transport;

    /// <summary>Opens a connection to this device; <paramref name="options"/> get <see cref="Transport"/> set.</summary>
    /// <param name="system">The actor system that runs the connection's stream.</param>
    /// <param name="protocol">The protocol under test.</param>
    /// <param name="options">Further settings; defaults when <c>null</c>.</param>
    public PatchbayConnection<TCommand, TEvent> Open<TCommand, TEvent>(
        ActorSystem system,
        IProtocol<TCommand, TEvent> protocol,
        ConnectionOptions? options = null) =>
        PatchbayConnection.Open(system, "fake-device", 1, protocol,
            (options ?? new ConnectionOptions()) with { Transport = Transport });

    /// <summary>Accepts the next connect attempt (now or when it comes).</summary>
    public void Accept() => _transport.AcceptNextConnect();

    /// <summary>Refuses the next connect attempt; the connection retries per its reconnect options.</summary>
    /// <param name="error">The reported error; a refused-connection <see cref="IOException"/> by default.</param>
    public void Refuse(Exception? error = null) =>
        _transport.RefuseNextConnect(error ?? new IOException("Connection refused by the fake device."));

    /// <summary>Drops the open connection, as if the device restarted or the cable was pulled.</summary>
    /// <param name="reason">How the drop is reported; <see cref="DisconnectReason.Transient"/> by default.</param>
    public void Drop(DisconnectReason reason = DisconnectReason.Transient) => _transport.Drop(reason);

    /// <summary>Sends bytes from the device on the open connection (or the next one).</summary>
    /// <param name="data">The bytes.</param>
    public void Send(ByteString data) => _transport.Push(data);

    /// <summary>Sends bytes from the device.</summary>
    /// <param name="data">The bytes.</param>
    public void Send(byte[] data) => Send(ByteString.FromBytes(data));

    /// <summary>Sends text from the device, encoded as UTF-8.</summary>
    /// <param name="text">The text.</param>
    public void Send(string text) => Send(ByteString.FromString(text, Encoding.UTF8));

    /// <summary>Waits for the next bytes the connection wrote to the device.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    public async Task<ByteString> ReceiveAsync(CancellationToken cancellationToken = default) =>
        await _received.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>Waits for the next bytes the connection wrote to the device, decoded as UTF-8.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    public async Task<string> ReceiveStringAsync(CancellationToken cancellationToken = default) =>
        (await ReceiveAsync(cancellationToken).ConfigureAwait(false)).ToString(Encoding.UTF8);

    /// <summary>Waits for the next connect attempt and returns its options.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    public async Task<TransportOptions> WaitForConnectAttemptAsync(CancellationToken cancellationToken = default) =>
        await _connectAttempts.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);

    private async Task PumpAsync()
    {
        await foreach (var message in _transport.Outbound.ReadAllAsync().ConfigureAwait(false))
        {
            switch (message)
            {
                case TransportData data:
                    _received.Writer.TryWrite(data.Data);
                    break;
                case ConnectTransport connect:
                    _connectAttempts.Writer.TryWrite(connect.Options);
                    break;
            }
        }
    }
}
