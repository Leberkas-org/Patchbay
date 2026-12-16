---
title: Patchbay.Modbus
---

![Patchbay Modbus](/modbus/logo.svg){.library-logo .light-only}
![Patchbay Modbus](/modbus/logo-dark.svg){.library-logo .dark-only}

Read and write registers of PLCs, sensors and other Modbus TCP devices from your Akka.NET application. Simple
reads are one `await`. Polling many registers becomes an Akka.Streams source you can filter and combine.

## What you get

- **Simple reads and writes.** `ReadAsync` and `WriteAsync`, no function codes or transaction IDs in your code.
- **Polling as a stream.** Describe what to poll and how often, and get an Akka.Streams `Source` back.
- **Change detection.** React only when a register value actually changes.
- **Backpressure.** A slow consumer slows down polling instead of piling up requests.

## Install

```shell
dotnet add package Patchbay.Modbus
```

## Example

```csharp
var client = new ModbusClient(actorSystem, new ModbusClientOptions { Host = "192.168.1.100", UnitId = 1 });
client.Connect();

ushort[] values = await client.ReadAsync(1000, 4);   // 4 holding registers from address 1000
await client.WriteAsync(1005, 1);
```

## Read next

- [**Getting Started**](./getting-started): connect, read, write, options.
- [**Polling**](./polling): poll registers as a stream, with change detection.
- [**Patchbay.Modbus vs NModbus**](./comparison): how it differs from a classic Modbus library.
