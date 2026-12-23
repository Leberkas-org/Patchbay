# Design

## Context

`Patchbay` gives a protocol a connection (`IPatchbayConnection<TCommand, TEvent>`: commands, events, state) and request/response on top of it (`RequestTracker`). A `RequestTracker` takes over the connection's `Events` and `StateChanges` readers, so anything else built on the same connection must not read those channels. `State` and `WaitUntilConnectedAsync` stay free to use.

See proposal.md for why polling moves into the base package.

## Goals / Non-Goals

**Goals:**
- One poll implementation for every library, usable with any async call (a `RequestTracker.SendAsync`, a protocol client's `ReadAsync`).
- Behaviour defined by `specs/connection-polling/spec.md`.

**Non-Goals:**
- Fire-and-forget polls whose answers arrive on the connection's `Events`. Can be built on top later if someone needs it.
- Change detection or value decoding. That stays in the protocol libraries (`Patchbay.Modbus` keeps `ChangeDetectionStage`).
- Moving `Patchbay.Modbus` onto `PatchbayConnection`.

## Decisions

### Shape: an extension on the connection with an async call

```csharp
await using var fast = connection.Poll(TimeSpan.FromSeconds(2), ct => client.ReadPowerAsync(ct));

await foreach (var result in fast.Results.ReadAllAsync())
{
    if (result.Succeeded) Show(result.Value);
    else log.Warning(result.Error, "Poll failed");
}
```

- `Poll<T>(this IPatchbayConnection<TCommand, TEvent>, TimeSpan interval, Func<CancellationToken, Task<T>> call, PollOptions? options = null)` returns `IPoll<T> : IAsyncDisposable` with `ChannelReader<PollResult<T>> Results`.
- `PollResult<T>` carries the value or the exception and the time the call started.
- The connection is only used for its state; the call decides what is sent. That keeps polling independent of a protocol's command and event types and lets a protocol client wrap it with typed sugar (`e3dc.Poll(interval, request)`).

Alternatives: an Akka.Streams `Source` like today's Modbus `Poll` (rejected: the family's public API is channel-based, and a `Source` needs a materializer at the call site); polls as connect-level configuration in `ConnectionOptions` (rejected: tiers start and stop at runtime).

### Loop instead of a ticking stream

One async loop per poll: wait until connected, call, deliver, wait for the next tick on a `PeriodicTimer`. The loop gives "no overlap" for free, because the next call cannot start before the previous one returned. `PeriodicTimer` coalesces ticks missed during a slow call into one, so a skipped tick does not cause a burst.

### Following the connection state without `StateChanges`

The loop checks `State` before each call. When the state is not `Connected` it awaits `WaitUntilConnectedAsync` and calls right away once it completes, which gives "poll right after connecting" on start and after every reconnect. It never reads `StateChanges`, so it can share a connection with a `RequestTracker`. A call that is in flight when the connection drops fails through the call itself (the tracker fails pending requests with `ConnectionLostException`) and is reported as a failed result.

When the connection closes for good, `WaitUntilConnectedAsync` throws `PatchbayConnectionException`; the poll then stops and completes its reader.

### Results buffer

A bounded channel per poll (default 16, set in `PollOptions`) with `DropOldest`. A poll that nobody reads keeps running and only the newest results are kept.

### Errors

Exceptions from the call become failed results. `OperationCanceledException` caused by stopping the poll is not reported; it ends the loop.

## Risks / Trade-offs

- [The connection drops between the state check and the call] → The call fails or is held by the connection's held-commands policy; either way the poll reports one failed or late result and the next loop iteration waits for the reconnect. No backlog builds, because the loop never has more than one call in flight.
- [Callers want fixed-rate timing including the call time] → Ticks come from `PeriodicTimer`, so the rate stays at the interval as long as calls are faster than the interval.
- [A failing device fills the reader with errors] → Bounded by the buffer size; the caller decides how to log.
