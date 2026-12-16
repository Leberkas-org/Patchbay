# Connections

Every Patchbay library talks to its device through the same kind of connection, provided by the `Patchbay` base package. Whether you use `Patchbay.Eiscp` or write your own protocol, a connection behaves the same way.

## What a connection gives you

| Member | Meaning |
|---|---|
| `Commands` | A `ChannelWriter<TCommand>`. Commands are sent in the order they are written. |
| `Events` | A `ChannelReader<TEvent>` with the decoded events, in the order they arrived. |
| `State` | `Connecting`, `Connected`, `Reconnecting` or `Closed`. |
| `StateChanges` | A `ChannelReader<ConnectionState>` with every change. |
| `WaitUntilConnectedAsync(ct)` | Completes once the state is `Connected`. |
| `DisposeAsync()` | Closes the connection for good. |

```csharp
await using var connection = PatchbayConnection.Open(actorSystem, "192.168.1.50", 4000, protocol);

await connection.Commands.WriteAsync(command);       // fine before it is connected

await foreach (var evt in connection.Events.ReadAllAsync())
    Console.WriteLine(evt);
```

`Open` returns at once. The connection is made in the background; commands written before that are held and sent as soon as it is connected. There is no actor per connection: the whole connection is one Akka.Streams graph running on your `ActorSystem`, so connecting twice to the same device is fine.

::: tip Keep reading `Events`
The events reader has a limited buffer (256 by default). When nobody reads it, the connection stops reading from the device and, during an outage, cannot notice that it is back. Read events even if you ignore most of them.
:::

## States

```
Connecting ──► Connected ──► Reconnecting ──► Connected ──► …
     │              │              │
     └──────────────┴──────────────┴──► Closed   (disposed, or reconnecting gave up)
```

- `Connecting`: opened, not connected yet. Failed first attempts keep it in this state.
- `Connected`: commands go straight to the device.
- `Reconnecting`: the connection was lost after it had been connected; new attempts are under way.
- `Closed`: final. Reached by disposing, or when reconnecting gives up.

```csharp
await foreach (var state in connection.StateChanges.ReadAllAsync())
    Console.WriteLine($"Device is {state}");
```

`StateChanges` completes after `Closed`. When nobody reads it, it keeps the latest 64 changes.

## Reconnect

After an unplanned loss (the device restarts, a cable is pulled, the peer resets the connection), the connection reconnects on its own. The first attempt starts at once; after that the delay doubles from `InitialDelay` up to `MaxDelay`, with ±20 % jitter.

`ConnectionOptions.Reconnect` takes Servus.Akka's `ReconnectOptions`:

| Option | Patchbay default | Meaning |
|---|---|---|
| `InitialDelay` | 250 ms | Delay before the second attempt. |
| `MaxDelay` | 30 s | Upper bound of the delay. |
| `Multiplier` | 2 | Growth of the delay per attempt. |
| `Jitter` | on | Spread each delay randomly by ±25 %. |
| `MaxAttempts` | none | Attempts after a loss before giving up. |
| `BufferPolicy` | `Replay` | `Replay` holds commands written while disconnected and sends them after reconnecting; `Drop` discards them. |
| `BufferSize` | 64 | How many commands are held; more are discarded. |

```csharp
var options = new ConnectionOptions
{
    Reconnect = ConnectionOptions.DefaultReconnect with { MaxAttempts = 5, BufferPolicy = ReconnectBufferPolicy.Drop },
    ConnectTimeout = TimeSpan.FromSeconds(5)
};
```

When `MaxAttempts` is reached, the state becomes `Closed` and reading `Events` ends with a `PatchbayConnectionException` whose `Endpoint` names the device. The smallest limit is one attempt.

Held commands are replayed in order. Device commands in the family are idempotent setters and queries, which is why `Replay` is the default; choose `Drop` when a late command would do harm.

Other settings in `ConnectionOptions`: `ConnectTimeout` (10 s), `IdleTimeout` (none; drops and re-makes a silent connection), `CommandBufferSize` (64), `EventBufferSize` (256) and `DisposeTimeout` (5 s).

## Refused connects on Windows

Akka IO retries a refused connect `akka.io.tcp.finish-connect-retries` times (5 by default, about 2 s each on Windows). With the default `ConnectTimeout` of 10 s, an attempt against a device that refuses connections therefore ends only after the timeout on Windows, while on Linux it fails at once. Reconnecting still works, just with longer attempts. Patchbay does not change this setting, because it belongs to your `ActorSystem`. To notice refusals at once, set it in your HOCON:

```hocon
akka.io.tcp.finish-connect-retries = 0
```

## Disposal

`DisposeAsync` stops reconnecting, closes the socket, completes `Events` without error, moves the state to `Closed` and stops the connection's stream. Commands not sent yet are discarded, and writing to `Commands` afterwards fails with a `ChannelClosedException`. When a protocol does not finish within `DisposeTimeout`, the stream is cut.
