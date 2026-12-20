# Design

## Context

`C:\turbo\TurboHomeConnect` (GitHub `Leberkas-org/TurboHomeConnect`) has 3 commits and tag `v0.1.0`, and `TurboHomeConnect` 0.1.0 is on nuget.org. Its tracked files:

| Old path | Content |
|---|---|
| `src/TurboHomeConnect` | library: REST commands, SSE event stream, OAuth flow, token stores |
| `tests/TurboHomeConnect.Tests` | 4 test files, xUnit v2 + `Akka.TestKit.Xunit2` + `Shouldly` |
| `samples/TurboHomeConnect.BlazorSample` | Blazor dashboard with Dockerfile |
| root | README, `turbo-client-pattern.md`, `docker-compose.yml`, `.env.example`, own build props, CI, release config |
| `docs/superpowers/` | old implementation plans, no user docs |

Two things in that repo are not what they look like:
- The README and package description say "built on TurboHTTP", and the README's builder table names `ITurboHttpClient` and `TurboClientOptions`. The code uses `HttpClient`, and the project has no TurboHTTP reference.
- The working tree has six untracked files (`Caching/`, `HomeConnectOAuthExtensions.cs`, `OAuthCallbackResult.cs`, `IHomeConnectCommand.cs`, `Internal/IRestCommand.cs`, `Internal/RestHelpers.cs`). They predate the typed command model, and with them present the project does not build (`CachingHomeConnectClient` implements the old interface).

Only `HomeConnectOAuthEndpoints.cs` needs ASP.NET Core. The flow's default callback receiver is an `HttpListener`, and `HomeConnectOAuthOptions.CallbackReceiver` is a plain `Func<Uri, CancellationToken, Task<AuthorizationCode>>`.

This repo's `.gitignore` has no entry for `.env` or `.tokens/`, which the sample uses for OAuth client secrets and refresh tokens.

## Goals / Non-Goals

**Goals:**
- A user of the core package never pulls in ASP.NET Core.
- The package page, docs and sample look and work like the other family members.

**Non-Goals:**
- Moving onto the `Patchbay` base connection (see the decision below).
- Reviving the uncommitted caching layer.
- New Home Connect endpoints or commands.

## Decisions

### Import: a plain copy, no history

The repo merges pull requests by squashing and does not allow merge commits, so any imported history would collapse into the PR's single commit. The tracked files are copied in instead, with these path mappings:

```
src/TurboHomeConnect                     -> src/Patchbay.HomeConnect
tests/TurboHomeConnect.Tests             -> src/Patchbay.HomeConnect.Tests
samples/TurboHomeConnect.BlazorSample    -> samples/Patchbay.HomeConnect.Sample
README.md, docker-compose.yml,
.env.example, turbo-client-pattern.md    -> import/homeconnect/   (sorted out before the PR)
everything else                          -> not copied
```

`.github/`, the root build files, `nuget.config` and `docs/superpowers/` are not copied, because the monorepo has its own and the plans are not user docs. The old repo stays on GitHub, archived, as the record of TurboHomeConnect's history.

Only tracked files are copied, so the six untracked files stay behind. The old repo is archived with them still uncommitted. *Alternative*: commit them in the old repo first. Rejected because they don't build against the current API.

### Two packages: core and ASP.NET Core integration

```
src/Patchbay.HomeConnect/              no ASP.NET Core reference
  ...OAuth/                            flow, options, HttpListener receiver, token stores
src/Patchbay.HomeConnect.AspNetCore/   FrameworkReference Microsoft.AspNetCore.App
  HomeConnectOAuthEndpoints.cs         MapHomeConnectOAuthCallback -> CallbackReceiver func
```

`HomeConnectOAuthEndpoints.cs` moves into the new project. Its namespace becomes `Patchbay.HomeConnect.AspNetCore`, matching the root-namespace rule in `package-distribution`. The sample references the AspNetCore package.

*Alternative*: keep the framework reference in the core package. Rejected because every console or worker user would pull in ASP.NET Core for two helper methods. The namespace rename already breaks every user once, so this is the cheapest moment to split.

### No `Patchbay` base connection

`IProtocol` encodes and decodes bytes over a Servus.Akka TCP transport. HomeConnect is HTTPS requests plus an SSE stream, already wrapped in `RestartSource.WithBackoff`. It keeps its own `StreamOwnerActor` and channel wiring, which matches the family's public API shape (`ChannelWriter` in, `ChannelReader` out, on a caller's `ActorSystem`). Whether the base package should get an HTTP/SSE flavour is a separate question.

### Versions and release

Both packages join `release-please-config.json` with `release-as: 1.1.0`, the same alignment Modbus and Midea got when they joined. The squashed PR is the only commit under both paths, so no `last-release-sha` is needed. The publish job's matrix picks up both paths without edits, because it reads release-please's released paths.

*Alternative*: continue at 0.2.0. Rejected because the family uses one major line, and 0.1.0 was published under another name anyway.

### Tests on xUnit v3

The test project uses the stack from `xunit-v3-mtp`: `xunit.v3.mtp-v2` and `Akka.TestKit.Xunit` (the xUnit v3 TestKit) at the versions that change settles, plus `Shouldly`. Usings change from `Akka.TestKit.Xunit2` to `Akka.TestKit.Xunit`. The 20 existing tests must pass unchanged apart from those edits. The endpoint mapping gets one test in the core test project via a `WebApplication` test host. A separate test project for the AspNetCore package would add a project for a single test.

### Secrets stay out of git

Before the merge, `.env` and `**/.tokens/` go into the root `.gitignore`. `.env.example` moves next to the sample as `samples/Patchbay.HomeConnect.Sample/.env.example`, and the root `docker-compose.yml` gains a `homeconnect-sample` service on port 5099 that reads `env_file` from there.

### Docs and branding

- `docs/homeconnect/` is built from the old README: getting started, the three usage patterns, OAuth, the builder reference. TurboHTTP mentions and the `ITurboHttpClient`/`TurboClientOptions` rows are corrected to `HttpClient`.
- `turbo-client-pattern.md` is not carried over. The family's channel pattern is already described in the Patchbay docs.
- Accent colour: teal `#14b8a6`. It is distinct from the blue, orange and purple already in use. `branding/homeconnect/` gets `logo.svg`, `logo-dark.svg` and `logo.png`, and `docs/.vitepress/theme/custom.css` gets an `html[data-library='homeconnect']` block.
- The package README is `src/Patchbay.HomeConnect/README.md`, with the same logo block as the others. The AspNetCore package gets a short README pointing to the main one.

## Risks / Trade-offs

- [Secrets in history] → The old repo's history was checked and holds no client secrets or tokens, and `.env`/`.tokens/` are ignored here before the sample arrives. The merge task re-checks with a history grep.
- [Akka TestKit on xUnit 4] → Settled by `xunit-v3-mtp` before this change starts.
- [Users of `MapHomeConnectOAuthCallback` miss the new package] → The method's absence is a compile error, and the README, docs and the deprecation note on `TurboHomeConnect` all name `Patchbay.HomeConnect.AspNetCore`.
- [Live API not covered by CI] → The SSE reconnect and OAuth flows are checked by hand against the Home Connect simulator before release, as the tasks say.

## Migration Plan

1. Land this change as one PR.
2. After the first `Patchbay.HomeConnect` release: deprecate `TurboHomeConnect` on nuget.org with `Patchbay.HomeConnect` as the alternative, and archive `Leberkas-org/TurboHomeConnect` with a README pointing here.

Rollback before release is reverting the PR. After release, the published packages stay, and a fix goes out as a new version.
