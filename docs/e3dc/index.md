---
title: Patchbay.E3dc
---

![Patchbay E3DC](/e3dc/logo.svg){.library-logo .light-only}
![Patchbay E3DC](/e3dc/logo-dark.svg){.library-logo .dark-only}

Read and control an E3DC S10 home battery from your Akka.NET application. The library talks to the device over your local network using RSCP, the encrypted protocol E3DC devices offer on port 5033.

## What you get

- **Requests and answers.** Read any RSCP tag, from live power flows to battery cells, and await the answer.
- **Polling.** E3DC devices never push data, so you poll. Fast values often, details only when needed.
- **Typed snapshots.** Turn answers into records such as `EmsPowerSnapshot` or `BatterySnapshot`.
- **Self-healing connection.** It reconnects and logs in again on its own when the connection drops.
- **A dashboard.** A ready-made web dashboard, also available as a container image.

## Install

```shell
dotnet add package Patchbay.E3dc
```

## Example

```csharp
await using var e3dc = new E3dcClientFactory(actorSystem).Connect("192.168.1.100", new E3dcConnectionOptions
{
    User = "you@example.com",
    Password = "your portal password",
    RscpKey = "the key set on the device"
});

var answer = await e3dc.SendAsync(RscpRequest.Create().Read(Ems.PowerPv, Ems.PowerHome, Ems.BatSoc));
var power = answer.ToEmsPowerSnapshot();
Console.WriteLine($"Solar {power!.PvWatts} W, home {power.HomeWatts} W, battery {power.Soc} %");
```

## Next

- [Getting started](./getting-started): set up RSCP on the device and connect.
- [Requests](./requests): build requests, read and write tags.
- [Polling](./polling): keep values fresh.
- [Typed snapshots](./snapshots): the records you can convert answers into.
- [Dashboard](./dashboard): the sample web dashboard and its container image.
- [RSCP protocol](./protocol/overview): how the protocol works and every tag.
