# Getting Started

## Prerequisites

- .NET 10.0 SDK or later
- A Midea-compatible air conditioner on your local network
- Your Midea cloud account credentials (MSmartHome or NetHome Plus app)

## Install

```bash
dotnet add package Patchbay.Midea
```

## Quick Start

### 1. Get Device Credentials from the Cloud

Before you can talk to the AC over LAN, you need the device's **token** and **key** from the Midea cloud. Patchbay.Midea includes cloud clients for this:

```csharp
using Patchbay.Midea.Cloud;

using var cloud = new MSmartHomeClient();
await cloud.LoginAsync("you@example.com", "your-password");

var devices = await cloud.GetDevicesAsync();
var creds = await cloud.GetTokenAsync(devices[0]);

Console.WriteLine($"Device: {devices[0].Name} (ID: {devices[0].Id})");
Console.WriteLine($"Token: {Convert.ToHexString(creds.Token)}");
Console.WriteLine($"Key:   {Convert.ToHexString(creds.Key)}");
```

You only need to do this once — save the token, key, and device ID for future use.

### 2. Connect and Control

```csharp
using Akka.Actor;
using Patchbay.Midea;

using var system = ActorSystem.Create("myapp");
using var client = MideaClientBuilder.Create()
    .Host("192.168.1.100")       // your AC's local IP
    .DeviceId(devices[0].Id)
    .Token(creds.Token)
    .Key(creds.Key)
    .Build(system);

// Query current state
var response = await client.RequestAsync(new QueryStateCommand());
if (response is StateResponse state)
{
    Console.WriteLine($"Power: {state.State.PowerOn}");
    Console.WriteLine($"Mode: {state.State.Mode}");
    Console.WriteLine($"Temperature: {state.State.IndoorTemperature}°C");
}

// Set temperature
await client.SendAsync(new SetStateCommand
{
    PowerOn = true,
    Mode = OperationMode.Cool,
    TargetTemperature = 22,
    FanSpeed = FanSpeed.Auto
});
```

### 3. Stream Responses

```csharp
// Receive all responses (state updates, unsolicited notifications)
await foreach (var msg in client.Responses.ReadAllAsync())
{
    if (msg is StateResponse s)
        Console.WriteLine($"Update: {s.State.IndoorTemperature}°C, {s.State.Mode}");
}
```

## Next Steps

- [Cloud Login Guide](/midea/guide/cloud-login) — detailed MSmartHome and NetHome Plus login flows
- [Device Control Guide](/midea/guide/device-control) — all commands and response handling patterns
- [API Reference](/midea/reference/client-api) — full type documentation
