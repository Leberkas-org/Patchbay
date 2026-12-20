---
title: Patchbay.HomeConnect
---

![Patchbay HomeConnect](/homeconnect/logo.svg){.library-logo .light-only}
![Patchbay HomeConnect](/homeconnect/logo-dark.svg){.library-logo .dark-only}

Control Home Connect appliances (Bosch, Siemens, Neff, Gaggenau) from your Akka.NET application through the Home Connect cloud API.

## What you get

- **Typed commands.** Appliances, status, settings, programs, options, commands and images, each with its own response type.
- **Live events.** Server-sent events for all appliances on the account or for one, delivered on a channel.
- **Self-healing event stream.** It reports a disconnect and resubscribes with backoff on its own.
- **OAuth built in.** An authorization code flow with token stores and automatic refresh, without ASP.NET Core.

## Install

```shell
dotnet add package Patchbay.HomeConnect
```

## Example

```csharp
using var client = HomeConnectBuilder.Create()
    .UseSimulator()
    .TokenProvider(oauth.GetAccessTokenAsync)
    .Build(actorSystem);

var appliances = await client.RequestAsync(new GetAppliancesCommand());
```

## Read next

- [**Getting Started**](./getting-started): register an app, authorize and send the first request.
- [**Usage Patterns**](./usage-patterns): requests, fire-and-forget commands, events and custom commands.
- [**OAuth**](./oauth): the authorization code flow and the two ways to receive its callback.
- [**Builder**](./builder): every builder option and its default.
