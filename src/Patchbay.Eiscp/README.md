<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="../../branding/eiscp/logo-dark.svg">
    <img src="../../branding/eiscp/logo.svg" alt="Patchbay EISCP" width="420">
  </picture>
</p>

# Patchbay.Eiscp

An [Akka.Streams](https://getakka.net/articles/streams/introduction.html)-based client for **eISCP**, the network control protocol of Onkyo, Integra and Pioneer AV receivers.

- **Discovery**: finds receivers on the local network via UDP broadcast.
- **Typed commands and events**: 280+ strongly-typed records (`SetMasterVolume`, `SystemPowerChanged`, …), generated from the community-maintained [onkyo-eiscp](https://github.com/mitchcapper/onkyo-eiscp) command catalog.
- **Channel-based API**: write commands to a `ChannelWriter`, read events from a `ChannelReader`. Framing and backpressure stay inside the stream.
- **Akka.NET native**: runs on your existing `ActorSystem` and plugs into `Microsoft.Extensions.DependencyInjection`.

Part of the **Patchbay** family of Akka.Streams protocol clients.

## Installation

```shell
dotnet add package Patchbay.Eiscp
```

## Usage

### Register the client

```csharp
builder.Services.AddSingleton(_ => ActorSystem.Create("my-system"));
builder.Services.AddPatchbayEiscp();
```

This registers an `IEiscpClientFactory`. Without dependency injection, create one directly with `new EiscpClientFactory(actorSystem)`.

### Find a receiver and connect

```csharp
using System.Net;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Connection;
using Patchbay.Eiscp.Events;

var receivers = await factory.DiscoverAsync(TimeSpan.FromSeconds(3));
var endpoint = receivers.FirstOrDefault()
    ?? new EiscpEndpoint(IPAddress.Parse("192.168.1.50"));

await using var receiver = factory.Connect(endpoint);
```

### Send commands

```csharp
await receiver.Commands.WriteAsync(new SetSystemPower("01"));     // power on
await receiver.Commands.WriteAsync(new SetInputSelector("10"));   // BD/DVD
await receiver.Commands.WriteAsync(new SetMasterVolume(30));

await receiver.Commands.WriteAsync(new MasterVolumeQuery());      // ask for current state
```

### React to events

The receiver reports every state change, including the ones caused by its remote or front panel.

```csharp
await foreach (var evt in receiver.Events.ReadAllAsync())
{
    switch (evt)
    {
        case SystemPowerChanged power:
            Console.WriteLine($"Power: {power.Value}");
            break;

        case MasterVolumeChanged volume:
            Console.WriteLine($"Volume: {volume.Level}");
            break;

        case RawEiscpEvent raw:
            Console.WriteLine($"Unmapped: {raw.Code}{raw.Parameter}");
            break;
    }
}
```

### Anything not covered by a typed command

```csharp
await receiver.Commands.WriteAsync(new RawEiscpCommand("PWR", "QSTN"));
```

`Patchbay.Eiscp.CommandCatalog` lists every known command, its valid values and the receiver models that support it, which is handy for building UIs.

## Sample

[`samples/Patchbay.Eiscp.WebRemote`](https://github.com/Leberkas-org/Patchbay/tree/master/samples/Patchbay.Eiscp.WebRemote) is a Blazor web remote showing power, input, volume and music controls, a command browser and a live protocol log.

## License

Apache-2.0
