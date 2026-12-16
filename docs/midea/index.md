---
layout: home
hero:
  name: Patchbay.Midea
  text: Control Midea AC over Local LAN
  tagline: Reactive Akka.Streams client for the Midea V3 protocol — no cloud required at runtime
  image:
    light: /icon.svg
    dark: /icon-dark.svg
    alt: Patchbay.Midea
  actions:
    - theme: brand
      text: Get Started
      link: /midea/getting-started
    - theme: alt
      text: View on GitHub
      link: https://github.com/Leberkas-org/Patchbay

features:
  - title: Local LAN Protocol
    details: Communicates directly with the AC unit over TCP — no cloud dependency at runtime. Ported 1:1 from the midea-local Python reference.
  - title: Cloud Discovery
    details: Built-in MSmartHome and NetHome Plus cloud clients to retrieve the device token and key needed for local authentication.
  - title: Reactive Streams
    details: Akka.Streams BidiFlow pipeline with automatic reconnect. Commands and responses flow through backpressure-aware channels.
  - title: Observability
    details: Structured logging via ILogger and OpenTelemetry traces and metrics via System.Diagnostics.ActivitySource.
---
