# Tasks

## 1. Baseline and version check

- [x] 1.1 Create branch `xunit-v3-mtp` from `master`, run `dotnet test Patchbay.slnx -c Release` and record the passed/skipped count per test project in a scratch file; verify every project passes
- [x] 1.2 In a scratch folder outside the repo, create a test project on `xunit.v3.mtp-v2` 4.0.4 with `Akka.TestKit.Xunit` 1.5.68 and one `TestKit` test that spawns an echo actor and calls `ExpectMsg`; verify with `dotnet test` whether it builds and passes, and record the chosen xUnit line (4.x if it passes, 3.2.2 otherwise) in the design's xUnit version section

## 2. Shared test setup

- [x] 2.1 Add `global.json` at the repo root selecting `Microsoft.Testing.Platform` as the test runner, and a `Directory.Build.props` condition that sets `OutputType=Exe` and `IsTestProject=true` for projects whose name ends in `.Tests`; verify `dotnet build Patchbay.slnx -c Release` still succeeds
- [x] 2.2 In `Directory.Packages.props`, replace `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk` and `Verify.Xunit` with `xunit.v3.mtp-v2` and `Verify.XunitV3` at the versions chosen in 1.2; verify `dotnet restore Patchbay.slnx` succeeds with no NU1xxx warnings

## 3. Move the test projects

- [x] 3.1 Move `Patchbay.Tests` and `Patchbay.Eiscp.Tests` to `xunit.v3.mtp-v2` and fix any v3 API differences; verify both pass with the counts from 1.1
- [x] 3.2 Move `Patchbay.Midea.Tests` the same way; verify it passes with the count from 1.1
- [x] 3.3 Move `Patchbay.Eiscp.Generator.Tests` to `xunit.v3.mtp-v2` and `Verify.XunitV3`; verify it passes with the count from 1.1, no `*.received.*` files appear, and `git diff --stat -- '*.verified.*'` shows no content change

## 4. CI and docs

- [x] 4.1 Change the test step in `.github/workflows/ci.yml` to `dotnet test --solution Patchbay.slnx --no-build -c Release`; verify the same command passes locally after a clean `dotnet build Patchbay.slnx -c Release`
- [x] 4.2 Update the root `README.md` "Building" section to the MTP command; verify the documented commands run as written on a clean clone
