# Getting Started

## Install

```shell
dotnet add package Patchbay.Eiscp
```

## Create the client factory

With dependency injection:

```csharp
builder.Services.AddSingleton(_ => ActorSystem.Create("my-system"));
builder.Services.AddPatchbayEiscp();
```

This registers an `IEiscpClientFactory`. Without dependency injection, create one with
`new EiscpClientFactory(actorSystem)`.

## Find a receiver and connect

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

If discovery finds nothing, for example because the receiver is in another subnet, give its address directly.

## Send commands

```csharp
await receiver.Commands.WriteAsync(new SetSystemPower(SystemPower.On));
await receiver.Commands.WriteAsync(new SetInputSelector(InputSelector.Dvd));
await receiver.Commands.WriteAsync(new SetMasterVolume(30));

await receiver.Commands.WriteAsync(new MasterVolumeQuery());      // ask for the current volume
```

For anything without a typed command, send the raw code:

```csharp
await receiver.Commands.WriteAsync(new RawEiscpCommand("PWR", "QSTN"));
```

## React to events

The receiver reports every state change, including the ones made with its remote or front panel.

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

## Connection state

The connection is opened in the background and opened again when the receiver restarts or the network drops.
Commands you write in the meantime are sent once it is back.

```csharp
await receiver.WaitUntilConnectedAsync();
Console.WriteLine(receiver.State);   // Connecting, Connected, Reconnecting or Closed

await foreach (var state in receiver.StateChanges.ReadAllAsync())
    Console.WriteLine($"Receiver is {state}");
```

## Options

`EiscpConnectionOptions` changes how a connection behaves.

```csharp
await using var receiver = factory.Connect(endpoint, new EiscpConnectionOptions
{
    QueryStatusOnConnect = true,
    Connection = new ConnectionOptions { Reconnect = ConnectionOptions.DefaultReconnect with { MaxAttempts = 5 } }
});
```

- `QueryStatusOnConnect` asks for power, volume and input after every connect, so your state is fresh.
- `Connection` holds the reconnect settings. See [Connections](/guide/connections).

## Command catalog

`Patchbay.Eiscp.CommandCatalog` lists every known command, its valid values and the receiver models that support
it. That is useful for building a UI.

## Sample

[`samples/Patchbay.Eiscp.WebRemote`](https://github.com/Leberkas-org/Patchbay/tree/master/samples/Patchbay.Eiscp.WebRemote)
is a Blazor web remote with power, input, volume and music controls, a command browser and a live protocol log.
