---
title: Patchbay.Eiscp
---

![Patchbay EISCP](/eiscp/logo.svg){.library-logo .light-only}
![Patchbay EISCP](/eiscp/logo-dark.svg){.library-logo .dark-only}

Control Onkyo, Integra and Pioneer AV receivers over your network. Patchbay.Eiscp speaks eISCP, the receivers'
network protocol, and gives you typed commands and events in your Akka.NET application.

## What you get

- **Discovery.** Finds receivers on the local network.
- **Typed commands and events.** More than 280 of them, such as `SetMasterVolume` or `SystemPowerChanged`.
- **Live state.** The receiver reports every change, including the ones made with its remote.
- **Self-healing connection.** It reconnects on its own after the receiver restarts or the network drops.

## Install

```shell
dotnet add package Patchbay.Eiscp
```

## Example

```csharp
var factory = new EiscpClientFactory(actorSystem);
var receivers = await factory.DiscoverAsync(TimeSpan.FromSeconds(3));

await using var receiver = factory.Connect(receivers[0]);
await receiver.Commands.WriteAsync(new SetSystemPower(SystemPower.On));
await receiver.Commands.WriteAsync(new SetMasterVolume(30));
```

## Read next

- [**Getting Started**](./getting-started): connect, send commands, react to events.
- [**Connections**](/guide/connections): connection state and reconnect settings, shared by all Patchbay libraries.
