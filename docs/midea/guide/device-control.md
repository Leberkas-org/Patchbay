# Device Control

Once you have the device credentials from the [cloud login](/midea/guide/cloud-login), you can connect and control the AC over LAN.

## Connecting

```csharp
using Akka.Actor;
using Patchbay.Midea;

using var system = ActorSystem.Create("myapp");
using var client = MideaClientBuilder.Create()
    .Host("192.168.1.100")
    .DeviceId(deviceId)
    .Token(token)
    .Key(key)
    .Build(system);
```

The client automatically performs the 8370 handshake (TCP key exchange) on connect. If the connection drops, it reconnects automatically on the next command.

## Querying State

```csharp
// Fire-and-forget query (response arrives via Responses channel)
await client.SendAsync(new QueryStateCommand());

// Request-response (waits for the response)
var response = await client.RequestAsync(new QueryStateCommand());
if (response is StateResponse state)
{
    Console.WriteLine($"Power: {state.State.PowerOn}");
    Console.WriteLine($"Mode: {state.State.Mode}");
    Console.WriteLine($"Target: {state.State.TargetTemperature}°C");
    Console.WriteLine($"Indoor: {state.State.IndoorTemperature}°C");
    Console.WriteLine($"Outdoor: {state.State.OutdoorTemperature}°C");
    Console.WriteLine($"Fan: {state.State.FanSpeed}");
    Console.WriteLine($"Swing: {state.State.SwingMode}");
    Console.WriteLine($"Eco: {state.State.EcoMode}");
    Console.WriteLine($"Turbo: {state.State.TurboMode}");
    Console.WriteLine($"Sleep: {state.State.SleepMode}");
    Console.WriteLine($"Humidity: {state.State.IndoorHumidity}%");
}
```

## Setting State

`SetStateCommand` uses nullable properties — only set the fields you want to change:

```csharp
// Turn on in cool mode at 22°C
await client.SendAsync(new SetStateCommand
{
    PowerOn = true,
    Mode = OperationMode.Cool,
    TargetTemperature = 22
});

// Change fan speed only
await client.SendAsync(new SetStateCommand
{
    FanSpeed = FanSpeed.Medium
});

// Toggle eco mode
await client.SendAsync(new SetStateCommand
{
    EcoMode = true
});
```

::: tip Merging State
When you set only some fields, you typically want to preserve the current state for the others. Query first, then merge:

```csharp
var current = ((StateResponse)await client.RequestAsync(new QueryStateCommand())).State;

await client.SendAsync(new SetStateCommand
{
    PowerOn = current.PowerOn,
    Mode = current.Mode,
    TargetTemperature = 24,  // only this changes
    FanSpeed = current.FanSpeed,
    SwingMode = current.SwingMode
});
```
:::

## Streaming Responses

The `Responses` channel receives all responses, including unsolicited state updates from the device:

```csharp
await foreach (var msg in client.Responses.ReadAllAsync())
{
    if (msg is StateResponse s)
        Console.WriteLine($"{s.State.Mode} {s.State.IndoorTemperature}°C");
}
```

## Reconnection

If the TCP connection drops (device restarts, network interruption, idle timeout), the client automatically reconnects when the next command is sent. The handshake is re-performed transparently. The `Responses` channel stays alive across reconnects.
