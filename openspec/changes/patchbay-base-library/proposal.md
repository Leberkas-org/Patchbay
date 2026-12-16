# Proposal

## Why

Eiscp, Modbus and Midea each carry their own connection actor with different gaps:
- Eiscp has channels but never reconnects.
- Modbus correlates requests but never reconnects.
- Midea reconnects on the next command and has copies of Akka's channel stages.

A user of the family gets a different connection behaviour per protocol, and every fix has to be made three times. With the lean transport in Servus.Akka 0.4.0 (lifecycle in the stream, reconnect, fake transport) the plumbing can live in one place. This change adds a `Patchbay` package that turns a protocol codec into a ready-to-use connection.

## What Changes

- New NuGet package `Patchbay` (project `src/Patchbay`, tests `src/Patchbay.Tests`), depending on Servus.Akka 0.4.0 and Akka.Streams.
- A generic connection with the family's channel API:
  - a `ChannelWriter` for commands and a `ChannelReader` for events
  - an observable connection state (connecting, connected, reconnecting, closed)
  - automatic reconnect with backoff
  - clean disposal
- Two ways for a protocol to plug in:
  - a simple byte codec (encode commands, decode events)
  - a lifecycle-aware stage for protocols that must act on connect, such as Midea's handshake
- Optional commands a protocol sends after every (re)connect.
- A request/response helper that matches replies to requests by a protocol-defined key, with a timeout. Modbus transaction IDs and Midea's tagged commands both fit it.
- Connections accept a replacement transport, so protocol tests run against an in-memory peer. The fake lives in an unpublished test helper project; no test code ships in the package.
- `Patchbay.Eiscp` moves onto the base package as the first user. Its public API stays the same; it gains automatic reconnect and a connection state.
- Out of scope:
  - moving Modbus and Midea onto the base (one change each, after `monorepo-layout`)
  - UDP discovery helpers (only Eiscp uses discovery today)
  - TLS

## Capabilities

### New Capabilities
- `device-connection`: how a Patchbay connection is opened, exposes commands, events and state, survives connection loss, and is disposed, plus how a protocol plugs into it.
- `request-correlation`: sending a request and awaiting its matching reply with a timeout over a Patchbay connection.

### Modified Capabilities

## Impact

- **Prerequisites:**
  - `monorepo-layout` is applied: the solution, shared props and the per-package release flow exist.
  - Servus.Akka 0.4.0 is on NuGet: change `lean-tcp-transport` in `servus.akka`.
- **Patchbay.Eiscp:**
  - `StreamOwnerActor`, `EiscpConnection` and the stream wiring in `EiscpClientFactory` are replaced by the base connection.
  - `IEiscpConnection` gains a `State` member: additive, released as a minor version.
- **New package `Patchbay`:** released independently through the per-package release flow, starting at 0.1.0.
- **Docs:** a "Building a protocol" page and a "Connections" page in the Patchbay docs site.
