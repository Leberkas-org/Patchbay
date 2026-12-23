<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="branding/logo-dark.svg">
    <img src="branding/logo.svg" alt="Patchbay" width="420">
  </picture>
</p>

**Patchbay** is a family of [Akka.Streams](https://getakka.net/articles/streams/introduction.html)-based protocol clients for [Akka.NET](https://getakka.net/). Each library speaks one device protocol, runs on your existing `ActorSystem`, and keeps framing, backpressure and connection handling inside the stream. The goal is easy use from Akka.NET, not raw performance.

Every protocol ships as its own NuGet package, versioned and released independently.

## Libraries

| Library | Protocol | Package | Docs |
|---|---|---|---|
| [Patchbay](src/Patchbay/README.md) | Shared base: connection, reconnect, request/response, test support | [![NuGet](https://img.shields.io/nuget/v/Patchbay.svg)](https://www.nuget.org/packages/Patchbay) | [README](src/Patchbay/README.md) |
| [Patchbay.Eiscp](src/Patchbay.Eiscp/README.md) | eISCP: Onkyo, Integra and Pioneer AV receivers | [![NuGet](https://img.shields.io/nuget/v/Patchbay.Eiscp.svg)](https://www.nuget.org/packages/Patchbay.Eiscp) | [README](src/Patchbay.Eiscp/README.md) |
| [Patchbay.Modbus](src/Patchbay.Modbus/README.md) | Modbus TCP: PLCs, inverters, heat pumps and other industrial devices | [![NuGet](https://img.shields.io/nuget/v/Patchbay.Modbus.svg)](https://www.nuget.org/packages/Patchbay.Modbus) | [README](src/Patchbay.Modbus/README.md) |
| [Patchbay.Midea](src/Patchbay.Midea/README.md) | Midea local LAN protocol (V3): Midea air conditioners | [![NuGet](https://img.shields.io/nuget/v/Patchbay.Midea.svg)](https://www.nuget.org/packages/Patchbay.Midea) | [README](src/Patchbay.Midea/README.md) |
| [Patchbay.E3dc](src/Patchbay.E3dc/README.md) | RSCP: E3DC S10 home batteries | [![NuGet](https://img.shields.io/nuget/v/Patchbay.E3dc.svg)](https://www.nuget.org/packages/Patchbay.E3dc) | [README](src/Patchbay.E3dc/README.md) |
| [Patchbay.HomeConnect](src/Patchbay.HomeConnect/README.md) | Home Connect cloud API: Bosch, Siemens, Neff and Gaggenau appliances | [![NuGet](https://img.shields.io/nuget/v/Patchbay.HomeConnect.svg)](https://www.nuget.org/packages/Patchbay.HomeConnect) | [README](src/Patchbay.HomeConnect/README.md) |
| [Patchbay.HomeConnect.AspNetCore](src/Patchbay.HomeConnect.AspNetCore/README.md) | OAuth callback endpoint for Patchbay.HomeConnect in ASP.NET Core apps | [![NuGet](https://img.shields.io/nuget/v/Patchbay.HomeConnect.AspNetCore.svg)](https://www.nuget.org/packages/Patchbay.HomeConnect.AspNetCore) | [README](src/Patchbay.HomeConnect.AspNetCore/README.md) |

## Repository layout

```
src/Patchbay.<Library>/          library source and its package README
src/Patchbay.<Library>.Tests/   tests
samples/                         runnable sample apps
docs/                            documentation site
branding/                        shared icon and per-library logos
```

## Building

```shell
dotnet build Patchbay.slnx -c Release
dotnet test --solution Patchbay.slnx -c Release
```

## License

Apache-2.0
