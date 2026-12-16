---
title: Patchbay.Midea
---

![Patchbay Midea](/midea/logo.svg){.library-logo .light-only}
![Patchbay Midea](/midea/logo-dark.svg){.library-logo .dark-only}

Control Midea air conditioners over your local network from your Akka.NET application. You need the Midea cloud
once, to fetch the device's token and key. After that, everything runs locally.

## What you get

- **Local control.** Read the state and set power, mode, temperature and fan speed over the LAN.
- **Cloud helpers.** Fetch the device token and key from your MSmartHome or NetHome Plus account.
- **Self-healing connection.** It reconnects on its own when the connection drops.
- **Observability.** Logging through `ILogger`, plus OpenTelemetry traces and metrics.

## Install

```shell
dotnet add package Patchbay.Midea
```

## Example

```csharp
using var client = MideaClientBuilder.Create()
    .Host("192.168.1.100")
    .DeviceId(deviceId)
    .Token(token)
    .Key(key)
    .Build(actorSystem);

await client.SendAsync(new SetStateCommand { PowerOn = true, Mode = OperationMode.Cool, TargetTemperature = 22 });
```

## Read next

- [**Getting Started**](./getting-started): get the device credentials, connect and control.
- [**Cloud Login**](./guide/cloud-login): the MSmartHome and NetHome Plus login in detail.
- [**Device Control**](./guide/device-control): all commands and responses.
