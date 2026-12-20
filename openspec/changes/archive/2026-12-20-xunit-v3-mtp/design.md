# Design

## Context

Four test projects, all on the same VSTest setup from `Directory.Packages.props`: `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.5, `Microsoft.NET.Test.Sdk` 17.14.2, plus `Verify.Xunit` 28.16.0 in `Patchbay.Eiscp.Generator.Tests`. `Patchbay.Testing` is a helper library with no xUnit reference, so it is unaffected. There is no `global.json`. CI runs `dotnet test Patchbay.slnx --no-build -c Release` on the .NET 10 SDK.

Package versions on nuget.org at the time of writing:

| Package | Latest | Depends on |
|---|---|---|
| `xunit.v3.mtp-v2` | 4.0.4 | |
| `Verify.XunitV3` | 33.9.4 | `xunit.v3.extensibility.core` 4.0.4 |
| `Akka.TestKit.Xunit` | 1.5.68 | `xunit.v3.extensibility.core` 3.2.2, `xunit.v3.assert` 3.2.2 |

`Akka.TestKit.Xunit` is not used by any project yet. `homeconnect-library` adds it, so the xUnit version chosen here has to work with it.

## Goals / Non-Goals

**Goals:**
- One test stack for the whole repo, chosen with the Akka TestKit in mind.
- The same tests pass before and after, with the same count.

**Non-Goals:**
- MTP extensions beyond what the runner needs (code coverage, retries, TRX reports, crash dumps).
- Restructuring tests or changing assertion style.

## Decisions

### Runner: MTP v2 through `xunit.v3.mtp-v2`

Test projects reference `xunit.v3.mtp-v2` and set `OutputType` to `Exe`. A repo-root `global.json` sets `"test": { "runner": "Microsoft.Testing.Platform" }`, which the .NET 10 SDK reads to run `dotnet test` in MTP mode.

*Alternative*: `xunit.v3` with VSTest (`xunit.runner.visualstudio` + `Microsoft.NET.Test.Sdk`). Rejected because it keeps the VSTest dependency the change is meant to drop.

The shared test settings (`OutputType`, `IsTestProject`) go into a `Directory.Build.props` condition on test projects, so a new test project like `Patchbay.HomeConnect.Tests` needs only its package references. The condition keys off the `.Tests` name suffix that the repo layout already requires.

### xUnit version: decided by a compatibility check against the Akka TestKit

The latest `Verify.XunitV3` needs xUnit 4.0.4, and the latest `Akka.TestKit.Xunit` is built against 3.2.2. The first task checks whether `Akka.TestKit.Xunit` 1.5.68 runs on 4.0.4. It uses a throwaway test project with one `TestKit`-based test that spawns an actor and expects a message.

- Works: the repo uses 4.0.4 and the latest `Verify.XunitV3`.
- Fails: the repo stays on the 3.2.2 line and pins the newest `Verify.XunitV3` built against 3.x.

**Result:** a `TestKit` test (spawn echo actor, `ExpectMsg`) built and passed on `xunit.v3.mtp-v2` 4.0.4 with `Akka.TestKit.Xunit` 1.5.68. The repo uses the 4.x line: `xunit.v3.mtp-v2` 4.0.4.

`Verify.XunitV3` is pinned to 32.0.1. Every Verify 33.x release runs a SponsorCheck build step that fails the build unless the consuming repo sets an MSBuild property declaring a sponsorship, a license, or a maintenance-fee exemption. Choosing one of those is the maintainer's call, not a build detail. 32.0.1 is the newest release without that step, and it passes the Generator tests on xUnit 4.0.4 with unchanged snapshots. Moving to 33.x later means adding the chosen property to `Directory.Build.props` and bumping the version.

*Alternative*: always use 4.x and solve the Akka question in `homeconnect-library`. Rejected because the answer could force a downgrade of the whole repo later.

### CI command

`ci.yml` runs `dotnet test --solution Patchbay.slnx --no-build -c Release`. In MTP mode the solution is passed as an option instead of positionally.

### Test code changes

Only the xUnit v3 API differences are edited, for example async lifetime methods returning `ValueTask` and `Verify.Xunit` usings becoming `Verify.XunitV3`. Snapshot files (`*.verified.*`) must not change. A changed snapshot means behaviour changed, not just the test stack.

## Risks / Trade-offs

- [Akka TestKit does not run on xUnit 4] → The check task decides before anything else changes. The fallback (3.2.2 line) is a version pin, not a redesign.
- [Snapshot naming differs between `Verify.Xunit` and `Verify.XunitV3`] → The Generator tests must pass with no new `*.received.*` files and no edits to `*.verified.*` files. If file names change, rename them in their own commit so the content diff stays empty.
- [Contributors' IDEs] → Rider and Visual Studio support MTP projects. A contributor on an old IDE can still run a test project directly with `dotnet run`.

## Migration Plan

One PR. Rollback is reverting it, because no package or public API is affected.
