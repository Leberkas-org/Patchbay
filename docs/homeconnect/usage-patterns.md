# Usage Patterns

The client takes commands on `client.Commands` and delivers responses and events on `client.Responses`. On top of that it offers three ways to work.

## Request and await a typed response

```csharp
var status = await client.RequestAsync(new GetStatusCommand(haId));
foreach (var s in status.Status)
    Console.WriteLine($"{s.Key} = {s.Value}");
```

`RequestAsync` returns the response type of the command, such as `StatusResponse` or `AppliancesResponse`. An awaited response does not appear on `Responses`. When the API answers with an error, the call throws `HomeConnectApiException` with `StatusCode`, `ErrorKey` and `CorrelationId`.

## Send and read the response from the channel

```csharp
await client.SendAsync(new SetSettingCommand(haId, "BSH.Common.Setting.PowerState",
    JsonSerializer.SerializeToElement("BSH.Common.EnumType.PowerState.On")));

await foreach (var msg in client.Responses.ReadAllAsync())
{
    if (msg is SettingUpdatedResponse u)
        Console.WriteLine($"set {u.SettingKey}");
}
```

## Subscribe to live events

```csharp
await client.SendAsync(new SubscribeEventsCommand());   // or new SubscribeEventsCommand(haId)

await foreach (var msg in client.Responses.ReadAllAsync())
{
    switch (msg)
    {
        case HomeConnectEventMessage e:
            foreach (var item in e.Items)
                Console.WriteLine($"{e.HaId}: {item.Key} = {item.Value}");
            break;
        case SubscriptionDisconnectedMessage drop:
            Console.WriteLine($"reconnecting after: {drop.Reason?.Message}");
            break;
    }
}
```

When the stream drops, the client posts a `SubscriptionDisconnectedMessage` and resubscribes with backoff, asking the token provider for a fresh token. Tune the backoff with `SseRestartSettings(...)` on the builder.

## Custom commands

For an endpoint the library doesn't cover, derive from `RestCommand<TResponse>`. `RestHelpers` and `DataEnvelope<T>` handle the Home Connect media type.

```csharp
public sealed record GetDoorStateCommand(string HaId) : RestCommand<DoorStateResponse>
{
    protected override HttpRequestMessage BuildRequest()
        => RestHelpers.Get($"api/homeappliances/{HaId}/status/BSH.Common.Status.DoorState");

    protected override async Task<DoorStateResponse> MapResponseAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        var data = await RestHelpers.ReadDataAsync(response, MyJsonContext.Default.DataEnvelopeStatusValue, ct);
        return new DoorStateResponse(CorrelationId, HaId, data.Value);
    }
}
```

## Readers

Several readers on `Responses` compete: each message goes to exactly one of them.
