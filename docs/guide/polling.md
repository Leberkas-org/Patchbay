# Polling

Many devices never push their state: you only learn a value by asking for it. `Poll` asks on a fixed interval and hands you every answer on a reader of its own.

```csharp
await using var connection = PatchbayConnection.Open(actorSystem, "192.168.1.50", 7, EchoProtocol.Create());
var tracker = new RequestTracker<int, Request, Reply>(connection, r => r.Id, e => e.Id);

await using var status = connection.Poll(
    TimeSpan.FromSeconds(2),
    ct => tracker.SendAsync(new Request(1, "status"), cancellationToken: ct));

await foreach (var result in status.Results.ReadAllAsync())
{
    if (result.Succeeded)
        Console.WriteLine($"{result.StartedAt:T} {result.Value!.Text}");
    else
        Console.WriteLine($"{result.StartedAt:T} failed: {result.Error.Message}");
}
```

The call can be anything that returns a task: a request through a `RequestTracker`, or a library method such as a read. Its cancellation token is cancelled when the poll stops.

## How a poll behaves

- **Only while connected.** No calls are made while the connection is down, and missed ticks are not made up, so a reconnect never sends a backlog.
- **Right after connecting.** The first call is made as soon as the connection is connected, and again right after every reconnect. Then it runs on the interval.
- **One call at a time.** A tick that comes due while the previous call still runs is skipped.
- **Errors are results.** A failed call arrives as a result with `Succeeded == false` and its `Error`, and the poll goes on.
- **A slow reader costs nothing.** When nobody reads `Results`, only the newest results are kept (16 by default, `PollOptions.ResultBufferSize`).

A poll only looks at the connection's state, so it works next to a `RequestTracker` on the same connection.

## Tiers

Run several polls on one connection to read fast-changing values often and the rest less often:

```csharp
await using var power = connection.Poll(TimeSpan.FromSeconds(2), ReadPowerAsync);
var details = connection.Poll(TimeSpan.FromSeconds(10), ReadDetailsAsync);
```

Values that hardly ever change are better read once after every connect: declare them as connect commands of the protocol (see [Connections](./connections)).

## Stopping

Dispose a poll to stop it. Its running call is cancelled, no further calls are made and `Results` completes. The connection and its other polls keep running, so a poll can run only while someone needs it, for example while a dashboard page is open.

Disposing the connection stops all of its polls.
