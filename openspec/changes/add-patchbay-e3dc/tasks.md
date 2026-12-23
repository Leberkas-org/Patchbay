# Tasks

## 1. Project setup

- [x] 1.1 Confirm `add-connection-polling` is implemented (`Poll` exists in `src/Patchbay`) before starting
- [x] 1.2 Create `src/Patchbay.E3dc` and `src/Patchbay.E3dc.Tests` (xUnit v3, MTP), add both to `Patchbay.slnx`, add `BouncyCastle.Cryptography` and `System.IO.Hashing` with pinned versions to `Directory.Packages.props`; verify `dotnet build Patchbay.slnx -c Release` passes
- [x] 1.3 Add the release-please entry for `src/Patchbay.E3dc` (component `Patchbay.E3dc`, pre-1.0 bumps) (initial version 0.1.0; the manifest entry is added by release-please at the first release, like the base package); verify `dotnet pack src/Patchbay.E3dc -c Release` produces `Patchbay.E3dc.<version>.nupkg` with icon, README and Apache-2.0 license

## 2. Protocol core

- [x] 2.1 Port `RscpDataType`, `RscpDataItem`, `RscpFrame`, `RscpCrypt` and the tag catalog to `Patchbay.E3dc.*` namespaces, and port their tests to xUnit v3; verify the crypt, frame, data item, data type and tag tests pass
- [x] 2.2 Port descriptors, `RscpRequest`, the device request builder and commands, with the request tests; verify a test builds one request for battery 0, inverter 0 and power meter 6 and encodes it as a single frame
- [x] 2.3 Port the typed snapshot conversions with their tests; verify each snapshot test passes and a response missing the required tags converts to nothing

## 3. Connection

- [x] 3.1 Build a simulated E3DC peer on the in-memory transport for tests (encrypts, answers auth and reads); verify it round-trips a frame with the crypt test vectors
- [x] 3.2 Implement the RSCP framing inside `E3dcProtocol` (first-block decrypt, length, CRC32 and magic checks); verify tests for a frame split across reads, two frames in one read, and a bad frame that closes the connection naming the RSCP key
- [x] 3.3 Implement authentication after every connect, holding requests until it succeeds and failing the connection on level 0; verify tests for held requests, re-authentication after reconnect, and a wrong password that closes the connection with no further attempts
- [x] 3.4 Verify the encryption state is fresh per connection with a test that reconnects mid-session and reads successfully afterwards, and that a late answer is discarded instead of answering the next request
- [x] 3.5 Implement `E3dcClientFactory`, `IE3dcConnection` and `E3dcConnectionOptions` with `SendAsync` over `RequestTracker` and one frame in flight; verify tests for a read, a write, an RSCP error answer, a timeout, and pending requests failing on connection loss
- [x] 3.6 Add connect-time reads to the options; verify a test where device info is re-delivered after a reconnect
- [x] 3.7 Add `Poll(interval, RscpRequest)` over the base poll; verify a test where a 2-second poll delivers responses while connected and none while disconnected
- [x] 3.8 Write `src/Patchbay.E3dc/README.md` (install, connect, read, poll) with an E3dc logo from `branding/e3dc`, and verify its example compiles in a docs example test

## 4. Dashboard

- [x] 4.1 Move the dashboard to `samples/Patchbay.E3dc.Dashboard`, rename project and namespaces, keep config section and settings; verify `dotnet build` passes and the four tabs load against the simulated device or a real S10
- [x] 4.2 Switch `RscpGatewayActor` to `IE3dcConnection`, `PollingActor` to a fast poll plus a medium poll that runs only while an SSE consumer is connected, and the startup reads to connect-time reads; verify the medium poll stops after the last browser tab closes and device info refreshes after a reconnect
- [x] 4.3 Update the Dockerfile to `sdk:10.0` / `aspnet:10.0` and the monorepo layout, and add an `e3dc-dashboard` service to `docker-compose.yml`; verify `docker compose build e3dc-dashboard` succeeds and the container serves the dashboard on port 8080
- [ ] 4.4 Add the `image` job to `.github/workflows/release.yml`, gated on `src/Patchbay.E3dc` in `paths_released`, pushing `ghcr.io/leberkas-org/e3dc-dashboard` with version, major.minor and `latest` tags from the release tag; verify the workflow passes `actionlint` and the job is skipped for a release of another package

## 5. Documentation

- [x] 5.1 Move the e3dc.net docs (guide, protocol, tag reference, screenshots) into `docs/e3dc`, rewrite them for the new API, and add the section to `docs/.vitepress/config.ts`; verify `npm run build` in `docs/` succeeds with no dead links
- [x] 5.2 Add `Patchbay.E3dc` to the root README library table; verify the links resolve

## 6. Integration

- [x] 6.1 Run `dotnet test --solution Patchbay.slnx -c Release` and verify all tests pass
- [ ] 6.2 Run the dashboard against a real E3DC S10 and verify live values, history, explorer and request builder work, including a reconnect after unplugging the network

## Workflow follow-up

- Archive this change after the first `Patchbay.E3dc` release and image push.
