# Proposal

## Why

TurboHomeConnect is the last of the user's own Turbo libraries still outside the Patchbay family. It already follows the family's channel pattern on an `ActorSystem`, but it has its own repo, build, release flow and branding, and it is published on nuget.org under the old name. Moving it in now, while the family is being renamed, means its users get one rename instead of two.

## What Changes

- TurboHomeConnect is copied into the repo (its history stays in the archived old repo, since PRs here are squashed):
  - library under `src/Patchbay.HomeConnect`
  - tests under `src/Patchbay.HomeConnect.Tests`
  - Blazor sample under `samples/Patchbay.HomeConnect.Sample`
- **BREAKING**: package ID becomes `Patchbay.HomeConnect` and root namespaces change from `TurboHomeConnect` to `Patchbay.HomeConnect`. Type names (`HomeConnectBuilder`, `IHomeConnectClient`, the commands, …) stay as they are.
- **BREAKING** (only for apps that host the OAuth callback in ASP.NET Core): `MapHomeConnectOAuthCallback` moves to a new package `Patchbay.HomeConnect.AspNetCore`. `Patchbay.HomeConnect` no longer references the ASP.NET Core shared framework. The built-in `HttpListener` callback and custom callback receivers stay in the core package.
- The tests move to xUnit v3 on Microsoft Testing Platform, with the Akka TestKit for xUnit v3.
- HomeConnect does not use the `Patchbay` base connection. It speaks HTTPS and server-sent events (SSE), not a byte protocol over TCP, so it keeps its own stream owner and SSE reconnect.
- Docs and branding join the family: a `docs/homeconnect/` section, `branding/homeconnect/` logos, a row in the root README. The README's claim that the library is built on TurboHTTP is wrong (it uses `HttpClient`) and is removed.
- The published `TurboHomeConnect` package is deprecated on nuget.org with `Patchbay.HomeConnect` as its alternative, and `Leberkas-org/TurboHomeConnect` is archived.
- Out of scope:
  - API changes beyond the namespace rename and the ASP.NET Core split
  - moving HomeConnect onto the `Patchbay` base package
  - the uncommitted work in the old repo's working tree (see design)

## Capabilities

### New Capabilities
- `home-connect-client`: how a Home Connect client is built on an `ActorSystem`, sends commands and requests, delivers responses and live appliance events over channels, keeps the event stream alive, and obtains OAuth access tokens.

### Modified Capabilities
- `package-distribution`: adds the rule that a library's integration with a host framework (ASP.NET Core here) ships as its own package, so the core package does not depend on that framework. This capability is introduced by `monorepo-layout`, which must be archived first.

## Impact

- **Prerequisites:**
  - `xunit-v3-mtp` is applied.
  - `monorepo-layout` is archived, so `package-distribution` exists as a main spec.
- **New packages:** `Patchbay.HomeConnect` and `Patchbay.HomeConnect.AspNetCore`, released independently through the per-package release flow.
- **Users of TurboHomeConnect 0.1.0:** must switch to `Patchbay.HomeConnect`, update `using TurboHomeConnect…` to `using Patchbay.HomeConnect…`, and add `Patchbay.HomeConnect.AspNetCore` if they call `MapHomeConnectOAuthCallback`.
- **Repos:** `C:\turbo\TurboHomeConnect` (GitHub `Leberkas-org/TurboHomeConnect`) is imported, then archived.
- **nuget.org:** the account-wide trusted publishing policy already covers new package IDs. `TurboHomeConnect` gets a deprecation.
- **Central packages:** `Akka.TestKit.Xunit` and `Shouldly` are added for the tests. The library adds no new runtime dependency.
