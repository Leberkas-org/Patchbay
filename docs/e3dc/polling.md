# Polling

An E3DC never sends data on its own. To keep values fresh, ask again and again. `Poll` sends a request on an interval and hands you every answer:

```csharp
await using var power = e3dc.Poll(TimeSpan.FromSeconds(2),
    RscpRequest.Create().Read(Ems.PowerPv, Ems.PowerBat, Ems.PowerGrid, Ems.PowerHome, Ems.BatSoc));

await foreach (var result in power.Results.ReadAllAsync())
{
    if (result.Succeeded)
        Show(result.Value!.ToEmsPowerSnapshot());
}
```

A poll only runs while the connection is up, polls right after every reconnect, never overlaps its own requests and reports failed requests as failed results. [Polling in the guide](../guide/polling) describes this in detail.

## Tiers

Run one poll per rate. The dashboard sample uses two:

- **Fast**, every 2 seconds: the power flows and the battery charge.
- **Medium**, every 10 seconds: battery, inverter, power meter, DCDC converter and wallbox details. It only runs while a browser is connected: the poll is started for the first viewer and disposed after the last one leaves.

## Values that rarely change

Device info, firmware version or emergency power state change rarely. Instead of polling them, list them as `ConnectReads`. They are sent after every login, so they are fresh again after the device rebooted, for example after a firmware update:

```csharp
var options = new E3dcConnectionOptions
{
    // User, Password, RscpKey ...
    ConnectReads = [RscpRequest.Create().Read(Info.SerialNumber, Info.SwRelease, Info.IpAddress)]
};

await foreach (var answer in e3dc.Events.ReadAllAsync())
{
    if (answer.ToDeviceInfo() is { } info)
        Console.WriteLine($"Firmware {info.SwRelease}");
}
```

Their answers arrive on `Events`, the reader for answers nobody waited for.
