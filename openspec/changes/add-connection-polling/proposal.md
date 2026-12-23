# Proposal

## Why

Many devices in the Patchbay family never push their state: Modbus devices and the E3DC home battery only answer when asked. Every library and sample writes its own polling loop today (`Patchbay.Modbus` `Poll`, the E3dc `RscpFlow` tick, the E3dc dashboard's polling actor), each with different behaviour while disconnected and on errors. The `Patchbay.E3dc` port needs polling, so this is the moment to build it once in the base package.

## What Changes

- Add polling to the `Patchbay` base package: call an async request/response method on a fixed interval and read the results from the poll's own reader.
- A poll only runs while its connection is connected, polls right after every connect, never overlaps a call still in flight and reports failed calls instead of hiding them.
- A poll is started and stopped at runtime through a handle, so a caller can run several polls at different rates (tiers) and start one only while someone needs it.
- Document polling in the docs guide next to connections and request/response.

## Capabilities

### New Capabilities
- `connection-polling`: periodic request/response calls on a Patchbay connection, tied to the connection's state.

### Modified Capabilities

None. Polling builds on `device-connection` and `request-correlation` without changing their requirements.

## Impact

- `src/Patchbay`: new public polling API, tests in `src/Patchbay.Tests`.
- `docs/guide`: a polling page.
- `Patchbay.Modbus` is not moved onto it here. It does not run on `PatchbayConnection` yet, so it has no connection state for a poll to follow; moving it is follow-up work, after which its `Poll` can wrap this one.
- First user: the `add-patchbay-e3dc` change.
