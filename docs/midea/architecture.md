# Architecture

Patchbay.Midea is a .NET library that communicates with Midea air conditioners over the local LAN using the V3 (8370) protocol. It uses Akka.Streams for reactive, backpressure-aware data flow.

## Data Flow

Commands flow down through an encoding stack, responses flow back up through a decoding stack. Both share a single TCP connection via a bidirectional Akka.Streams `BidiFlow`.

```mermaid
graph LR
    App[Your App] -->|SendAsync / RequestAsync| Client[MideaClient]
    Client -->|TaggedCommand| CmdCh[Command Channel]
    CmdCh --> Encode[BidiStage Encode]
    Encode -->|0xAA → 5A5A → 8370| TCP[TCP :6444]
    TCP --> Device[Midea AC]
    Device --> TCP
    TCP -->|8370 → 5A5A → 0xAA| Decode[BidiStage Decode]
    Decode -->|TaggedResponse| RspCh[Response Channel]
    RspCh --> Client
    Client -->|Responses channel| App
```

## Protocol Encoding Stack

Each command passes through three encoding layers before hitting the wire:

```mermaid
graph TB
    A["AcMessageBuilder<br/>0xAA message: header + body + serial + CRC-8 + checksum"] --> B
    B["PacketBuilder<br/>5A5A packet: 40-byte header + AES-ECB encrypted body + MD5"] --> C
    C["V3Security.Encode8370<br/>8370 frame: counter + AES-CBC encrypted payload + SHA-256 signature"]
```

Responses are decoded in reverse order: `Decode8370 → PacketBuilder.Parse → AcResponseParser.Parse`.

## BidiFlow Pipeline

The `MideaBidiStage` is a stateful Akka.Streams `GraphStage` with two phases:

**Phase 1 — Handshake:** On connect, the stage sends an 8370 handshake request (unencrypted token), receives the handshake response, and derives the TCP session key via `V3Security.DeriveTcpKey`. Commands are buffered during this phase.

**Phase 2 — Ready:** Commands are encoded through the full stack and pushed to TCP. Incoming bytes are framed, decoded, and pushed as `TaggedResponse` to the response channel.

```mermaid
graph LR
    subgraph BidiStage
        direction TB
        HS[Handshake FSM]
        ENC[Encode Path]
        DEC[Decode Path]
    end
    CmdIn[commandIn] --> ENC
    ENC --> BytesOut[bytesOut → TCP]
    BytesIn[TCP → bytesIn] --> DEC
    DEC --> RspOut[responseOut]
    HS -.->|Phase 1: derive TCP key| ENC
    HS -.->|Phase 1: derive TCP key| DEC
```

## Reconnection

If the TCP connection drops, `StreamOwnerActor` detects the stream completion and sets `_connected = false`. On the next command, it re-materializes a fresh pipeline (new `BidiStage` + new TCP connection + new handshake). The command and response channels survive across reconnects.

An idle timeout (3 minutes) detects half-open TCP connections where the device silently drops the connection without sending a FIN.

## Component Overview

| Component | Namespace | Responsibility |
|-----------|-----------|---------------|
| `MideaClientBuilder` | `Patchbay.Midea` | Fluent API to configure and build a client |
| `MideaClient` | `Patchbay.Midea` | Public API: send commands, receive responses |
| `StreamOwnerActor` | `Patchbay.Midea` | Akka actor that materializes the stream pipeline |
| `MideaBidiStage` | `Patchbay.Midea.Transport` | BidiFlow: handshake + encode/decode |
| `V3Security` | `Patchbay.Midea.Protocol` | 8370 framing, AES-CBC, TCP key derivation |
| `PacketBuilder` | `Patchbay.Midea.Protocol` | 5A5A packet build/parse, AES-ECB, MD5 |
| `AcMessageBuilder` | `Patchbay.Midea.Protocol` | 0xAA message serialization with CRC-8 |
| `AcResponseParser` | `Patchbay.Midea.Protocol` | C0/A0/A1 response body parsing |
| `MSmartHomeClient` | `Patchbay.Midea.Cloud` | MSmartHome cloud login + device discovery |
| `NetHomePlusClient` | `Patchbay.Midea.Cloud` | NetHome Plus cloud login + device discovery |
| `MideaTelemetry` | `Patchbay.Midea` | OpenTelemetry ActivitySource + Meter |
