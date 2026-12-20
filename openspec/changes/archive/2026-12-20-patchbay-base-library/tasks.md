# Tasks

## 1. Setup

- [x] 1.1 Confirm `monorepo-layout` is applied and Servus.Akka 0.4.0 is on NuGet, and verify `dotnet package search Servus.Akka --exact-match` lists 0.4.0
- [x] 1.2 Add `src/Patchbay` and `src/Patchbay.Tests` to `Patchbay.slnx` with Servus.Akka 0.4.0 in `Directory.Packages.props`, and verify `dotnet build Patchbay.slnx` succeeds
- [x] 1.3 Register `Patchbay` as a release-please package (released at 1.1.0 to align with the family, not 0.1.0) and verify the release-please config validates in a dry run

## 2. Connection core

- [x] 2.1 Add `IPatchbayConnection`, `ConnectionState`, `ConnectionOptions`, `IProtocol` and `PatchbayConnectionException`, and verify the build succeeds with XML docs on every public type
- [x] 2.2 Implement `PatchbayConnection.Open` with the lifecycle stage and the `FromStage` protocol shape, and verify fake-transport tests cover the command/event round trip, the state sequence and `WaitUntilConnectedAsync`
- [x] 2.3 Implement `Protocol.FromCodec` with per-connection re-materialization, and verify a test shows framing state reset after a reconnect
- [x] 2.4 Wire `ReconnectingTransport` with the default options, and verify the tests for a device restart, the attempt limit (state closed, events reader fails naming the endpoint) and held-command replay order pass
- [x] 2.5 Implement connect commands and verify a test shows they precede replayed caller commands after a reconnect
- [x] 2.6 Implement disposal and verify the tests for dispose-while-reconnecting, write-after-dispose and no leftover actors or streams pass
- [x] 2.7 Add `FakeDevice` in the unpacked `src/Patchbay.Testing` project and verify one test drives a connection only through it
- [x] 2.8 Add an integration test against a local TCP echo server that is stopped and restarted, and verify the connection returns to connected
- [x] 2.9 Write the "Connections" and "Building a protocol" docs pages and verify the docs site builds

## 3. Request correlation

- [x] 3.1 Implement `RequestTracker` and `KeySequence`, and verify tests for out-of-order replies, unsolicited events, timeout, late reply, cancellation, connection loss and wrap-around pass
- [x] 3.2 Document request/response in "Building a protocol" with a short example, and verify the example compiles in a test

## 4. Eiscp on the base

- [x] 4.1 Rewrite `EiscpClientFactory.Connect` on `PatchbayConnection` with the Eiscp codec, delete `StreamOwnerActor` and `EiscpConnection`, and verify the existing Eiscp tests pass unchanged
- [x] 4.2 Add `State` to `IEiscpConnection` and the opt-in status queries on connect, and verify a fake-transport test sees the queries after a reconnect
- [x] 4.3 Verify the README usage example still compiles and connecting twice to the same receiver no longer fails on actor names
- [ ] 4.4 (Skipped: the maintainer decided against the cable test) Run the sample against a real receiver, unplug and replug its network cable, and verify events resume without restarting the sample

## 5. Release

- [x] 5.1 Verify CI passes and the release PR proposes `Patchbay` 1.1.0 and `Patchbay.Eiscp` 1.1.0
- [x] 5.2 After the release, verify both packages are on nuget.org with icon and README, and that `Patchbay.Eiscp` lists `Patchbay` as a dependency
