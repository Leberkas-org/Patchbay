<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="../../branding/midea/logo-dark.svg">
    <img src="../../branding/midea/logo.svg" alt="Patchbay MIDEA" width="420">
  </picture>
</p>

# Patchbay.Midea

Reactive [Akka.Streams](https://getakka.net/) client for Midea air conditioners via the local LAN protocol (V3).

Part of the **Patchbay** family of Akka.Streams protocol clients. Full documentation: [leberkas-org.github.io/Patchbay/midea](https://leberkas-org.github.io/Patchbay/midea/).

## Installation

```shell
dotnet add package Patchbay.Midea
```

## Usage

```csharp
using Patchbay.Midea;

using var client = new MideaClientBuilder()
    .Host("192.168.1.100")
    .DeviceId(0x1234567890AB)
    .Token(tokenBytes)
    .Key(keyBytes)
    .Build(actorSystem);

// Request-response
var response = await client.RequestAsync(new QueryStateCommand());
if (response is StateResponse state)
    Console.WriteLine($"Temperature: {state.State.IndoorTemperature}°C");

// Fire-and-forget
await client.SendAsync(new SetStateCommand
{
    PowerOn = true,
    Mode = OperationMode.Cool,
    TargetTemperature = 22,
    FanSpeed = FanSpeed.Auto
});

// Stream all responses (notifications, unsolicited updates)
await foreach (var msg in client.Responses.ReadAllAsync())
{
    if (msg is StateResponse s)
        Console.WriteLine($"Update: {s.State.IndoorTemperature}°C");
}
```

## Getting Token & Key

Use [midea-local](https://github.com/wuwentao/midea_ac_lan) or similar tools to extract the device token and key from the Midea cloud.

## License

Apache-2.0
