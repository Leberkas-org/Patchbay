---
layout: home
hero:
  name: Patchbay
  text: Protocol clients for Akka.NET
  tagline: Akka.Streams-based clients that plug devices into your existing ActorSystem. One package per protocol, released independently.
  image:
    light: /icon.svg
    dark: /icon-dark.svg
    alt: Patchbay
  actions:
    - theme: brand
      text: Eiscp
      link: /eiscp/
    - theme: alt
      text: Modbus
      link: /modbus/
    - theme: alt
      text: Midea
      link: /midea/
    - theme: alt
      text: HomeConnect
      link: /homeconnect/
    - theme: alt
      text: E3dc
      link: /e3dc/

features:
  - title: Patchbay.Eiscp
    details: eISCP client for Onkyo, Integra and Pioneer AV receivers. Discovery, 280+ typed commands and events, channel-based API.
    link: /eiscp/
    linkText: Eiscp docs
  - title: Patchbay.Modbus
    details: Modbus TCP client with async reads and writes, stream-based polling and built-in change detection.
    link: /modbus/
    linkText: Modbus docs
  - title: Patchbay.Midea
    details: Local LAN (V3) client for Midea air conditioners, with cloud helpers to fetch the device token and key.
    link: /midea/
    linkText: Midea docs
  - title: Patchbay.HomeConnect
    details: Home Connect cloud client for Bosch, Siemens, Neff and Gaggenau appliances. Typed commands, live events and a built-in OAuth flow.
    link: /homeconnect/
    linkText: HomeConnect docs
  - title: Patchbay.E3dc
    details: RSCP client for E3DC S10 home batteries. Encrypted requests, polling tiers, typed snapshots and a ready-made dashboard image.
    link: /e3dc/
    linkText: E3dc docs
---

## One family, one approach

Every Patchbay library follows the same shape: a framed wire protocol as an Akka.Streams `BidiFlow` over a transport, a strongly typed command and event model on top, and an API that runs on the `ActorSystem` you already have. The goal is easy use from Akka.NET, not raw performance. HomeConnect is the exception on the wire: it talks HTTPS and server-sent events to a cloud API, with the same channel-based API on top.

Each protocol ships as its own NuGet package, `Patchbay.<Protocol>`, with its own version and changelog.

The shared connection plumbing lives in the `Patchbay` base package: one [connection model](/guide/connections) with state, automatic reconnect and request/response for every library, and a short path to [building a new protocol](/guide/building-a-protocol).

## Libraries and accents

Each library has its own accent colour, used in its logo and in its section of these docs. The Patchbay icon stays the same for all of them.

| Library | Accent | Package |
|---|---|---|
| [Patchbay.Eiscp](/eiscp/) | <span class="accent-swatch" style="background:#47aef8"></span> `#47aef8` blue | [Patchbay.Eiscp](https://www.nuget.org/packages/Patchbay.Eiscp) |
| [Patchbay.Modbus](/modbus/) | <span class="accent-swatch" style="background:#e8770e"></span> `#e8770e` orange | [Patchbay.Modbus](https://www.nuget.org/packages/Patchbay.Modbus) |
| [Patchbay.Midea](/midea/) | <span class="accent-swatch" style="background:#8b5cf6"></span> `#8b5cf6` purple | not yet published |
| [Patchbay.HomeConnect](/homeconnect/) | <span class="accent-swatch" style="background:#14b8a6"></span> `#14b8a6` teal | not yet published |
| [Patchbay.E3dc](/e3dc/) | <span class="accent-swatch" style="background:#22c55e"></span> `#22c55e` green | not yet published |
