# Requests

Every request is one RSCP frame, and the device answers each frame with one frame. `SendAsync` sends a request and returns the answer as an `RscpDataResponse`.

## Reading tags

Build a request from tag descriptors. Each RSCP namespace has a class in `Patchbay.E3dc.Descriptors`:

```csharp
var answer = await e3dc.SendAsync(RscpRequest.Create()
    .Read(Ems.PowerPv, Ems.PowerBat, Ems.PowerGrid, Ems.PowerHome)
    .Read(Ems.BatSoc));
```

Batteries, inverters, power meters and wallboxes are indexed devices. Read them with `FromDevice` and the device's index:

```csharp
var answer = await e3dc.SendAsync(RscpRequest.Create()
    .FromDevice(Bat.Device, 0, b => b.Read(Bat.Rsoc, Bat.ChargeCycles))
    .FromDevice(Pm.Device, 6, b => b.Read(Pm.PowerL1, Pm.PowerL2, Pm.PowerL3)));
```

Everything you put into one request goes out as a single frame.

## Writing tags

`Write` sets a value. The overloads pick the RSCP data type from the C# type:

```csharp
await e3dc.SendAsync(RscpRequest.Create()
    .Container(Ems.SetPower, set => set
        .Write(Ems.SetPowerMode, (byte)EmsMode.Charge)
        .Write(Ems.SetPowerValue, 3000)));
```

## Other commands

- `ReadTagsCommand` reads raw `RscpTag` values, for tags without a descriptor.
- `WriteTagCommand` writes one tag with a raw value.
- `RawItemsCommand` sends prepared `RscpDataItem`s as they are, for example a history query container.

## The answer

`RscpDataResponse.Items` holds the items of the answer frame. Use [typed snapshots](./snapshots) to turn them into records, or read the items yourself.

A tag the device cannot serve comes back with the data type `Error`. That is part of the answer, not an exception, and the connection stays open.

`SendAsync` throws:

- `TimeoutException` when no answer came within the timeout (5 seconds by default, or the one you pass).
- `ConnectionLostException` when the connection dropped while the request was waiting.

A late answer is never mixed up with a later request: the library discards it when it finally arrives.
