# Building a protocol

A Patchbay protocol client is a codec plus a thin public facade. The `Patchbay` package does the rest: the channel API, connection state, reconnect, connect commands, request/response and test support.

```shell
dotnet add package Patchbay
```

## 1. The codec

The simple case is a byte codec: a `BidiFlow` that turns commands into bytes and bytes into events, with framing.

```csharp
using System.Text;
using Akka.IO;
using Akka.Streams.Dsl;
using Patchbay;

var protocol = Protocol.FromCodec(() => BidiFlow.FromFlows(
    Flow.Create<string>().Select(line => ByteString.FromString(line + "\n")),
    Framing.Delimiter(ByteString.FromString("\n"), maximumFrameLength: 1024)
        .Select(frame => frame.ToString(Encoding.UTF8))));
```

`FromCodec` takes a factory and creates a fresh codec for every connection, so half a frame from a dropped connection never ends up in the next one, and state your codec learns on the way (Eiscp learns the receiver's line terminator from its first message) starts over after a reconnect. There is also an overload taking a `BidiFlow` blueprint; it is materialized again per connection, but variables captured outside the materialization are shared.

Connect and disconnect notifications never reach a codec.

## 2. Commands after connect

Many devices only report changes. To start every connection with the current state, declare connect commands. They are sent after every connect and reconnect, before any command the caller wrote while disconnected:

```csharp
var protocol = Protocol.FromCodec(CreateCodec, connectCommands: () => [new PowerQuery(), new VolumeQuery()]);
```

The function is called on every connect, so it can depend on current settings.

## 3. Lifecycle-aware protocols

Some protocols must act on connect, for example run a handshake before any command may be sent. For those, write a stage that sees the transport's messages itself:

```csharp
var protocol = Protocol.FromStage(BidiFlow.FromGraph(new MyHandshakeStage()));
```

The stage is a `BidiFlow<TCommand, ITransportOutbound, ITransportInbound, TEvent>`. On its bottom side it receives `TransportConnected`, `TransportData`, `TransportDisconnected`, `TransportReconnecting` and `TransportError` from Servus.Akka's transport, and sends `TransportData`. To hold caller commands until the handshake is done, simply do not pull its command inlet until then. The stage is materialized once per opened connection and keeps its state across reconnects, so it must reset its handshake on every `TransportConnected`.

Both shapes get the same channel API, state, reconnect and disposal behaviour.

## 4. Request/response

Devices that answer requests (Modbus transaction IDs, tagged commands) use `RequestTracker`. It writes a request, waits for the first event with the same key and passes every other event on:

```csharp
public sealed record Request(int Id, string Text);

public sealed record Reply(int Id, string Text);

public static class EchoProtocol
{
    public static IProtocol<Request, Reply> Create() => Protocol.FromCodec(() => BidiFlow.FromFlows(
        Flow.Create<Request>().Select(r => ByteString.FromString($"{r.Id}:{r.Text}\n")),
        Framing.Delimiter(ByteString.FromString("\n"), maximumFrameLength: 1024)
            .Select(frame => frame.ToString().Split(':', 2))
            .Select(parts => new Reply(int.Parse(parts[0]), parts[1]))));
}

public sealed class EchoClient : IAsyncDisposable
{
    private readonly PatchbayConnection<Request, Reply> _connection;
    private readonly RequestTracker<int, Request, Reply> _tracker;
    private readonly KeySequence<int> _ids = new(max: 9999);

    public EchoClient(ActorSystem system, string host, int port, ConnectionOptions? options = null)
    {
        _connection = PatchbayConnection.Open(system, host, port, EchoProtocol.Create(), options);
        _tracker = new RequestTracker<int, Request, Reply>(_connection, r => r.Id, e => e.Id);
    }

    public ConnectionState State => _connection.State;

    /// <summary>Replies nobody waited for.</summary>
    public ChannelReader<Reply> Unsolicited => _tracker.Events;

    public async Task<string> EchoAsync(string text, CancellationToken ct = default)
    {
        var request = new Request(_ids.Next(_tracker.IsPending), text);
        var reply = await _tracker.SendAsync(request, cancellationToken: ct);
        return reply.Text;
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
```

- The event key function returns `null` for events that are not replies; those, and replies that come too late, appear on `tracker.Events`.
- `SendAsync` fails with a `TimeoutException` naming the request after the timeout (5 s by default, per call or per tracker), and is cancelled by its token.
- When the connection is lost or closed, every pending request fails at once with `ConnectionLostException`. Requests sent while reconnecting are held like other commands.
- `KeySequence<TKey>` hands out keys for protocols that number their own requests. It wraps after a maximum (the key type's by default) and skips keys that are still pending.
- The tracker reads the connection's `Events` and `StateChanges`; read them from the tracker instead.

## 5. The facade

Expose whatever suits your protocol: the connection itself, or a wrapper with your own type names as `Patchbay.Eiscp` does with `IEiscpConnection`. Keep your library's DI extension (`AddPatchbay<Protocol>()`) in your package; the base only offers the building blocks.

## 6. Tests without a device

The repo's test helper project `src/Patchbay.Testing` (not published; test code stays out of the packages) has `FakeDevice`, an in-memory device. It accepts, refuses and drops connections when the test says so, shows the bytes the connection wrote and sends bytes back:

```csharp
var device = new FakeDevice();
device.Accept();
await using var connection = device.Open(actorSystem, protocol);

await connection.Commands.WriteAsync("PWR?");
Assert.Equal("PWR?\n", await device.ReceiveStringAsync());

device.Send("PWR=1\n");
Assert.Equal("PWR=1", await connection.Events.ReadAsync());

device.Drop();      // the connection reconnects ...
device.Accept();    // ... and gets back in
```

To test a facade that opens its own connection, pass `device.Transport` as `ConnectionOptions.Transport`.
