# Proposal

## Why

The Patchbay libraries live in separate repos (Patchbay.Eiscp, TurboModbus, TurboMidea) that share the same architecture but drift apart: each has its own connection actor, build setup, release flow and branding. A shared base library is planned next, and keeping a base package and its users in step is much simpler in one repo, where one PR can change both and CI tests them together. Doing it now, while the family is being renamed from Turbo to Patchbay, means the package renames happen once.

## What Changes

- The GitHub repo `Leberkas-org/Patchbay.Eiscp` is renamed to `Leberkas-org/Patchbay` and becomes the home of all Patchbay libraries.
- TurboModbus and TurboMidea move into the repo with their git history preserved, under `src/Patchbay.Modbus` and `src/Patchbay.Midea` (plus their tests and samples).
- **BREAKING** (Modbus, Midea): package IDs become `Patchbay.Modbus` and `Patchbay.Midea`; root namespaces change from `TurboModbus`/`TurboMidea` to `Patchbay.Modbus`/`Patchbay.Midea`. Type names (`ModbusClient`, `MideaClientBuilder`, …) stay as they are.
- The already published `TurboModbus` package is deprecated on nuget.org with `Patchbay.Modbus` as its alternative. `TurboMidea` was never published, so nothing to deprecate.
- One solution (`Patchbay.slnx`) and shared build settings (`Directory.Build.props`, central package versions in `Directory.Packages.props`) replace the per-repo setups.
- Releases become per package: release-please runs as a monorepo, each package gets its own version, changelog and tag (`Patchbay.Eiscp-v1.0.1`), and one release workflow publishes each released package through NuGet trusted publishing. The Modbus/Midea tag-push workflows with a stored `NUGET_API_KEY` go away.
- Every package ships the shared Patchbay icon, its own README and the Apache-2.0 license; each library gets its own accent colour for its logo.
- The two VitePress doc sites (Modbus, Midea) become one Patchbay docs site with a section per library, deployed to GitHub Pages from this repo.
- `Patchbay.Eiscp` keeps its package ID, namespaces and version line (next release after 1.0.0).

Out of scope: the shared `Patchbay` base library (its own change), moving libraries onto it, HomeConnect, and MQTT.

## Capabilities

### New Capabilities
- `package-distribution`: how Patchbay libraries are named, versioned, released and published as NuGet packages, including package metadata (icon, readme, license) and how renamed predecessors are deprecated.

### Modified Capabilities
<!-- None: no existing specs yet. -->

## Impact

- **Users of TurboModbus 0.1.0** (about 170 downloads): must switch to `Patchbay.Modbus` and update `using TurboModbus` to `using Patchbay.Modbus`.
- **Repos**: `C:\turbo\TurboModbus` (GitHub `leberkas-org/TurboModbus`) and `C:\turbo\TurboMidea` (no remote) are imported, then archived. The `Patchbay.Eiscp` GitHub URL keeps redirecting after the rename.
- **nuget.org**: the trusted publishing policy must be updated to repo `Patchbay`; `Patchbay.Modbus` and `Patchbay.Midea` need the policy too (it is account-wide, so one policy covers all). `TurboModbus` gets a deprecation.
- **CI**: `ci.yml`, `release.yml`, release-please config and manifest are rewritten for several packages; a docs workflow is added.
- **Branding**: Modbus's own Turbo logo files are replaced by the shared `branding/` assets plus per-library variants.
- **Code**: namespaces and project names in Modbus and Midea; no behaviour change in any library.
