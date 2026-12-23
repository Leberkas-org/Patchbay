# Design

## Context

The source is `Leberkas-org/e3dc.net` (local checkout `C:\code\e3dc-connector`), about 1,850 lines in `src/E3dc.Net` plus the dashboard sample. Its pipeline (`RscpFlow`, `RscpConnection`) opens a `TcpClient` inside a `SelectAsync`, wraps it in `RestartFlow.WithBackoff`, authenticates in `Task.Run` and merges a `Source.Tick` for polling. `RscpCrypt` chains the IV across frames in each direction, so its state belongs to one connection. RSCP has no request ID on the wire: the device answers each frame with one frame, in order.

`Patchbay.Eiscp` is the reference for a library on `PatchbayConnection` (`EiscpClientFactory`, `EiscpProtocol`, in-memory transport for tests). See proposal.md for motivation.

## Goals / Non-Goals

**Goals:**
- Same public building blocks as today (tag descriptors, `RscpRequest` builder, typed snapshots), on the shared connection.
- The dashboard keeps all four tabs (dashboard, history, explorer, request builder) and its current HTTP API.

**Non-Goals:**
- New RSCP features beyond what `e3dc.net` supports today. History queries stay in the dashboard, as now.
- Pipelining several RSCP frames on one connection.
- Anything about the existing `E3dc` NuGet package or the `e3dc.net` repository.

## Decisions

### Protocol as a lifecycle-aware stage

`E3dcProtocol` plugs in with `Protocol.FromStage`, not `FromCodec`, because it must run the authentication exchange after each `TransportConnected` and hold caller requests until it succeeds. On every `TransportConnected` the stage creates a new `RscpCrypt` and a new framing state, so the cipher never carries over. Inside the stage:

- **Framing:** decrypt received bytes in 32-byte blocks as they arrive (the cipher chains across frames), read magic, control and length from the first block of a frame, and cut the frame once its padded length is in. Wrong magic or CRC32 fails the stage with an `E3dcProtocolException` that names the RSCP key. Reconnecting is not possible from a protocol: Servus' `ReconnectStage` treats a `DisconnectTransport` from above as a final stop. Over TCP a bad frame means a wrong key anyway, and retrying it would only hammer the device.
- **Authentication:** send the auth frame, wait for the answer. Level > 0 releases held requests; level 0 fails the stage with an `E3dcAuthenticationException`. A failing protocol first cancels the connection stage's command outlet with its error; `ConnectionStage` now keeps that error, so the connection closes as failed with the protocol's exception as inner exception.
- **Reply timeout:** when an answer does not come within `ReplyTimeout`, the stage stops waiting, counts one late answer and sends the next request. RSCP answers in order, so the next frames that arrive while late answers are counted are discarded. The connection stays open.
- **Connect-time reads** are the protocol's `ConnectCommands`, configured on the client options. Their answers carry no pending key and so land on the events reader.

Alternative: keep `RscpConnection` and only swap the outer flow (rejected: it keeps raw sockets, so no in-memory tests and no shared reconnect).

### Request/response through `RequestTracker`, one frame in flight

Each request carries a local key from `KeySequence<uint>`. The stage sends one frame at a time and stamps the answer frame with the key of the request it answers, then sends the next. `RequestTracker` then matches answers, applies timeouts and fails pending requests on connection loss. One in flight matches today's `SelectAsync(1)` and avoids relying on device behaviour with several outstanding frames.

The `RscpClient` handler registry (`Subscribe<T>` with `DynamicInvoke`) is replaced by the tracker's events reader, as in the rest of the family.

### Public surface

- `E3dcClientFactory.Connect(host, E3dcConnectionOptions, port = 5033)` returns `IE3dcConnection` with `SendAsync(IRscpCommand, timeout, ct)`, `Events`, `State`, `StateChanges` and `Poll(interval, RscpRequest)`; credentials and RSCP key live in `E3dcConnectionOptions`, next to the base `ConnectionOptions`.
- `Poll` wraps the base `connection.Poll(interval, ct => SendAsync(request, ct: ct))`.
- `RscpClientBuilder`, `RscpFlow`, `RscpFlowSettings` and `RscpConnection` are dropped.
- Namespaces become `Patchbay.E3dc`, `Patchbay.E3dc.Protocol`, `Patchbay.E3dc.Messages`, `Patchbay.E3dc.Descriptors`, `Patchbay.E3dc.Tags`.

### Dashboard on the new client

- `RscpGatewayActor` talks to `IE3dcConnection` instead of `RscpClient`.
- `PollingActor` becomes two base polls: fast (always on) and medium, started on the first SSE consumer and disposed after the last. The startup reads (info, EP, HA, UM) become connect-time reads, so they also refresh after a reconnect.
- Project, namespaces and `E3dc.Net.*` names become `Patchbay.E3dc.Dashboard`; config section `E3DC` and settings stay as they are, so existing container setups keep working.

### Container image

A new `image` job in `release.yml`, alongside `publish`, runs only when `paths_released` contains `src/Patchbay.E3dc`. It checks out the release tag, logs in to ghcr with `GITHUB_TOKEN` (`packages: write`), and builds `samples/Patchbay.E3dc.Dashboard/Dockerfile` with the repo root as context, tagging the release version, major.minor and `latest`. The Dockerfile moves from the `10.0-preview` images to `sdk:10.0` and `aspnet:10.0` and copies `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `src/Patchbay` and `src/Patchbay.E3dc`, like the other sample Dockerfiles. `docker-compose.yml` gets an `e3dc-dashboard` service for local runs.

### Packaging and release

- release-please entry `src/Patchbay.E3dc`, component `Patchbay.E3dc`, starting at 1.0.0 (`initial-version`), since the API comes from the already released `e3dc.net`.
- `BouncyCastle.Cryptography` and `System.IO.Hashing` go into `Directory.Packages.props` with pinned versions instead of today's floating `2.*` and `9.*`.
- Tests move from xUnit v2 + FluentAssertions to xUnit v3 on Microsoft Testing Platform like the other test projects; the existing protocol tests (crypt, frame, data item, data type, tag, request, snapshots) carry over.

## Risks / Trade-offs

- [No E3DC available in CI] → An in-memory simulated device covers encryption, auth and request/response; the existing crypt and frame tests use known byte vectors. A manual check against a real S10 is a task before release.
- [One frame in flight limits throughput] → Matches today's behaviour; the dashboard's load (one fast and one medium poll plus ad-hoc requests) fits easily.
- [Docker job is new for the repo] → It is gated on the E3dc release path only, and the image is built locally with `docker build` before the first release, so the first CI run only adds login and push.

## Open Questions

- Accent color for the E3dc logo and docs. Any color not used by the other libraries works; it only affects branding assets.
