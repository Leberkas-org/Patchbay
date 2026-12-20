# Design

## Context

Today each library builds the same pipeline by hand. A stream-owner actor joins a `BidiFlow` codec to `TcpStream().OutgoingConnection` and feeds it from a `ChannelReader`, or from `Source.Queue` in Modbus.

| Library | Command/event wiring | Request/response | Reconnect | Extras |
|---|---|---|---|---|
| Eiscp (`Connection/StreamOwnerActor.cs`) | Akka's `ChannelSource`/`ChannelSink` | — | none | — |
| Modbus (`StreamOwnerActor.cs`) | `Source.Queue` | transaction IDs; pending replies in a dictionary of actor refs | none | — |
| Midea (`StreamOwnerActor.cs`, `Transport/MideaBidiStage.cs`) | its own `ChannelSource`/`ChannelSink` copies | tagged commands | on the next command | 3-minute idle timeout; V3 handshake inside its bidi stage |

Servus.Akka 0.4.0 (change `lean-tcp-transport`) provides:
- `ITransportFactory` with in-stream lifecycle messages
- `TcpTransport` and `ReconnectingTransport`

All are `ByteString` based.

## Goals / Non-Goals

**Goals:**
- Writing a new protocol client means writing a codec plus a thin public facade, nothing else.
- Eiscp's public API keeps compiling unchanged.

**Non-Goals:**
- A generic DI or hosting abstraction across protocols. Each library keeps its own `Add…` extension; the base only offers the building blocks they call.
- Discovery helpers, TLS, metrics.

## Decisions

**Connection type: `PatchbayConnection<TCommand, TEvent>`** implements `IPatchbayConnection<TCommand, TEvent>`:
- `Commands` (`ChannelWriter<TCommand>`) and `Events` (`ChannelReader<TEvent>`)
- `State` (`ConnectionState`), plus `StateChanges` as a `ChannelReader<ConnectionState>`, keeping the family's channel style
- `WaitUntilConnectedAsync(CancellationToken)`
- `DisposeAsync()`

Protocol packages either expose it directly or wrap it. `IEiscpConnection` wraps it to keep its own type name.

**One stream, no owner actor.** `PatchbayConnection.Open(ActorSystem, endpoint, IProtocol<TCommand,TEvent>, ConnectionOptions)` materializes one graph:
- `ChannelSource.FromReader(commands)`
- the protocol stage: `BidiFlow<TCommand, ITransportOutbound, ITransportInbound, TEvent>`
- the reconnecting TCP transport
- `ChannelSink.FromWriter(events)`

A small lifecycle stage injects the initial `ConnectTransport`, maps `TransportConnected`/`TransportReconnecting`/`TransportDisconnected` to `ConnectionState` and publishes it. Disposal completes the command channel and awaits the stream's completion task with a timeout.

*Alternative:* keep a stream-owner actor per connection. Rejected: the actor only held the materialization. Without an actor there is no naming clash, as Eiscp's `eiscp-{address}-{port}` name can collide on a second connect, and no supervision to configure.

**Two protocol shapes.** Both are expressed as `IProtocol<TCommand, TEvent>`:
- `Protocol.FromCodec(BidiFlow<TCommand, ByteString, ByteString, TEvent> codec, connectCommands?)` is the simple case. An adapter wraps bytes in `TransportData`, drops lifecycle messages before the codec, and re-materializes the codec on every connect so framing state never leaks across connections.
- `Protocol.FromStage(BidiFlow<TCommand, ITransportOutbound, ITransportInbound, TEvent>)` is for lifecycle-aware protocols. It sees `TransportConnected`/`TransportDisconnected` and can hold commands until its handshake is done. Midea's `MideaBidiStage` fits this shape when Midea migrates.

*Alternative:* one shape only, the lifecycle stage. Rejected: Eiscp and Modbus would each have to write the same adapter.

**Re-materializing the codec per connection.** Eiscp's decoder learns the message terminator from the first frame through a `TaskCompletionSource`. Resetting per connection keeps that correct after a reconnect to a different receiver firmware. The adapter is a stage that rebuilds the inner codec through its sub-materializer on each `TransportConnected`.

**Connect commands.** `connectCommands` is a `Func<IEnumerable<TCommand>>` evaluated on every connect. The lifecycle stage emits them right after `TransportConnected`, before replayed caller commands. Eiscp ships none by default and offers an opt-in option for power, volume and input queries.

**Reconnect options.** `ConnectionOptions.Reconnect` passes straight through to Servus.Akka's `ReconnectOptions`, with these defaults:
- unlimited attempts
- 250 ms initial delay, 30 s maximum
- replay policy
- buffer of 64

When the transport gives up with a fatal error, the lifecycle stage fails the events channel with a `PatchbayConnectionException` naming the endpoint.

**Request correlation: `RequestTracker<TKey, TRequest, TEvent>`**, used by a protocol facade:
- `SendAsync(request, timeout?, ct)` registers a pending `TaskCompletionSource` in a `ConcurrentDictionary`, writes the request to `Commands` and returns the task.
- A filter between the connection's events and the public events reader completes matching entries. Unmatched events pass through.
- On `ConnectionState.Reconnecting` or `Closed` every pending entry fails with `ConnectionLostException`.
- `KeySequence` (for 16-bit and 32-bit keys) skips pending keys.

*Alternative:* the Modbus way, with actor refs per request. Rejected: needs an actor per call and death-watch plumbing for no gain.

**Channel stages.** Akka's built-in `ChannelSource`/`ChannelSink` are used everywhere. Midea's copies are deleted when Midea migrates.

**Testing.** No test code ships in the `Patchbay` package. `FakeDevice` and an in-memory `FakeTransport` live in `src/Patchbay.Testing`, a project that is never packed and is referenced by the repo's test projects. `PatchbayConnection.Open` accepts an `ITransportFactory` override, so protocol tests run without sockets.

**Package and versioning.** `Patchbay` starts at 0.1.0, pre-1.0 until Modbus and Midea have migrated and the API has settled. `Patchbay.Eiscp` takes a minor bump for the additive `State`.

## Risks / Trade-offs

- [Two repos must be released in order] → this change starts only after Servus.Akka 0.4.0 is on NuGet. During development a local project reference to a `servus.akka` checkout is allowed but never committed.
- [Replaying held commands can repeat a non-idempotent command] → replay is the default because device commands in the family are idempotent setters or queries. The option allows drop per connection.
- [Re-materializing the codec per connection hides state that a protocol wants to keep] → protocols needing cross-connection state use the lifecycle shape.
- [Eiscp's behaviour changes: it now reconnects instead of ending the event stream] → called out in the release notes. Callers that relied on the event stream ending can set an attempt limit of 0.

## Migration Plan

1. Release Servus.Akka 0.4.0.
2. Add `src/Patchbay` and its tests.
3. Move Eiscp onto it on a branch: delete `StreamOwnerActor` and `EiscpConnection`, rewrite the `Connect` body of `EiscpClientFactory` and keep its signature.
4. Release `Patchbay` 0.1.0 and `Patchbay.Eiscp` 1.1.0 together.

Rollback: re-release Eiscp from the previous tag. The base package has no other consumers yet.
