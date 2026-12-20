# Proposal

## Why

Every test project in the repo runs on xUnit v2 through VSTest. xUnit v2 gets no new features, and the next library to join the family (`Patchbay.HomeConnect`) should start on the current stack instead of being converted twice. Moving the whole repo at once keeps one test stack, because `dotnet test` on a solution cannot cleanly mix VSTest and Microsoft Testing Platform (MTP) projects.

## What Changes

- All test projects move from xUnit v2 to xUnit v3 and run as stand-alone test executables on MTP:
  - `Patchbay.Tests`
  - `Patchbay.Eiscp.Tests`
  - `Patchbay.Eiscp.Generator.Tests`
  - `Patchbay.Midea.Tests`
- A `global.json` at the repo root selects MTP as the `dotnet test` runner.
- Central package versions swap the VSTest packages (`xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Verify.Xunit`) for their xUnit v3 counterparts.
- The CI test step changes to the MTP form of `dotnet test`.
- Test code changes only where the xUnit v3 API differs. No test is removed or weakened.
- Out of scope:
  - new tests
  - Modbus tests (Modbus has no test project yet)
  - the HomeConnect test project (it arrives with `homeconnect-library`, already on xUnit v3)

## Capabilities

### New Capabilities

None. This is a tooling change with no behaviour change in any package, so the change sets `skip_specs: true`.

### Modified Capabilities

None.

## Impact

- **Contributors:** `dotnet test Patchbay.slnx` changes form. Test projects can also be run directly as executables. IDE test explorers that support MTP keep working.
- **CI:** `.github/workflows/ci.yml` test step.
- **Packages on nuget.org:** none. Test projects are not packable, so no package version changes.
- **Follow-on:** `homeconnect-library` depends on this change.
