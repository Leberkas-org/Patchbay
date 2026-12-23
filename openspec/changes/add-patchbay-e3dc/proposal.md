# Proposal

## Why

The E3DC client (`Leberkas-org/e3dc.net`) is already Akka.Streams-based but lives outside the family and builds its own sockets, reconnect, authentication and polling. Bringing it into the monorepo as `Patchbay.E3dc` gives it the shared connection behaviour and tests, and gives E3DC owners a client that matches the rest of Patchbay. The library is named after the device rather than its protocol (RSCP), because E3DC is the only vendor using RSCP and users search for "E3DC".

## What Changes

- New package `Patchbay.E3dc` (namespace `Patchbay.E3dc.*`, Apache-2.0): RSCP over TCP for E3DC S10 home batteries, running on `PatchbayConnection`.
- The RSCP framing, CRC32 check and Rijndael-256 encryption move over; the encryption state starts fresh for every connection.
- Authentication runs after every connect and reconnect; device info and other rarely changing values are re-read after every reconnect.
- Requests are awaitable request/response calls; tag descriptors, the fluent request builder and the typed snapshots move over.
- Polling uses the base package's polling from `add-connection-polling`. The library's own single-interval polling is dropped.
- The full dashboard sample moves to `samples/Patchbay.E3dc.Dashboard`. Its fast and medium polling tiers use base-package polls, and its startup reads become connect-time reads.
- The dashboard is published as a container image to `ghcr.io/leberkas-org/e3dc-dashboard` with every `Patchbay.E3dc` release. This is the first image the monorepo publishes.
- Docs move into the Patchbay docs site under `docs/e3dc`; tests move to `src/Patchbay.E3dc.Tests` on xUnit v3.

## Capabilities

### New Capabilities
- `e3dc-client`: talking to an E3DC S10 over RSCP: connecting, authenticating, encryption, request/response, connect-time reads, typed snapshots and polling.

### Modified Capabilities
- `package-distribution`: adds publishing a sample's container image together with its library's release.

## Impact

- New: `src/Patchbay.E3dc`, `src/Patchbay.E3dc.Tests`, `samples/Patchbay.E3dc.Dashboard`, `docs/e3dc`, a logo in `branding/e3dc`.
- Changed: `Patchbay.slnx`, `release-please-config.json`, `.release-please-manifest.json`, `.github/workflows/release.yml` (image job), `docker-compose.yml`, docs sidebar, root README library table.
- Dependencies: `BouncyCastle.Cryptography` (Rijndael-256) and `System.IO.Hashing` (CRC32) move into the central package list.
- Depends on `add-connection-polling` being implemented first.
