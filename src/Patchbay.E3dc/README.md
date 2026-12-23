<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="../../branding/e3dc/logo-dark.svg">
    <img src="../../branding/e3dc/logo.svg" alt="Patchbay E3DC" width="420">
  </picture>
</p>

# Patchbay.E3dc

[Akka.Streams](https://getakka.net/) client for E3DC S10 home batteries over RSCP, the encrypted protocol E3DC devices offer on your local network.

Part of the **Patchbay** family of Akka.Streams protocol clients. Full documentation: [leberkas-org.github.io/Patchbay/e3dc](https://leberkas-org.github.io/Patchbay/e3dc/).

## Installation

```shell
dotnet add package Patchbay.E3dc
```

## Usage

```csharp
using Patchbay.E3dc;
using Patchbay.E3dc.Descriptors;
using Patchbay.E3dc.Messages;

await using var e3dc = new E3dcClientFactory(actorSystem).Connect("192.168.1.100", new E3dcConnectionOptions
{
    User = "you@example.com",           // E3DC portal login
    Password = "your portal password",
    RscpKey = "the key set on the device"
});

// Ask once
var answer = await e3dc.SendAsync(RscpRequest.Create().Read(Ems.PowerPv, Ems.PowerHome, Ems.BatSoc));
Console.WriteLine($"Solar: {answer.ToEmsPowerSnapshot()!.PvWatts} W");

// Or keep asking: E3DC devices never push data
await using var power = e3dc.Poll(TimeSpan.FromSeconds(2), RscpRequest.Create().Read(Ems.PowerPv, Ems.PowerHome));
await foreach (var result in power.Results.ReadAllAsync())
{
    if (result.Succeeded)
        Console.WriteLine($"Home: {result.Value!.ToEmsPowerSnapshot()!.HomeWatts} W");
}
```

The RSCP key is set on the device's touchscreen under Personalize, User Profile, RSCP Password.

## License

Apache-2.0
