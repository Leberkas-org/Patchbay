# package-distribution Specification

## Purpose

Defines how each Patchbay library reaches its users as a NuGet package: its name, its version and release cadence, how it is published, what the package contains, and how a package that was renamed points its users to its successor.

## Requirements

### Requirement: One package per library under the Patchbay prefix
Each Patchbay library SHALL be published as its own NuGet package whose ID is `Patchbay.<Library>` and whose root namespace equals the package ID.

#### Scenario: Modbus package identity
- **WHEN** a user installs the Modbus library
- **THEN** the package ID is `Patchbay.Modbus` and its public types live under the `Patchbay.Modbus` namespace

#### Scenario: Midea package identity
- **WHEN** a user installs the Midea library
- **THEN** the package ID is `Patchbay.Midea` and its public types live under the `Patchbay.Midea` namespace

#### Scenario: Eiscp keeps its identity
- **WHEN** a user upgrades `Patchbay.Eiscp` from 1.0.0 to the next release
- **THEN** the package ID and namespaces are unchanged

### Requirement: Independent versions per package
Each package SHALL have its own semantic version and changelog; a release of one package SHALL NOT change the version of another package that has no changes of its own.

#### Scenario: Change in one library only
- **WHEN** a fix lands that touches only the Modbus library and its release is made
- **THEN** only `Patchbay.Modbus` gets a new version, and `Patchbay.Eiscp` and `Patchbay.Midea` keep theirs

#### Scenario: Release tag names the package
- **WHEN** a package is released
- **THEN** its git tag and GitHub release name the package and version, for example `Patchbay.Eiscp-v1.0.1`

#### Scenario: Eiscp version line continues
- **WHEN** the first release of `Patchbay.Eiscp` from the monorepo is made
- **THEN** its version follows on from 1.0.0 rather than starting over

### Requirement: Publishing without stored API keys
Packages SHALL be published to nuget.org only from the repository's release workflow, using short-lived credentials from NuGet trusted publishing; no long-lived NuGet API key SHALL be stored in the repository.

#### Scenario: Released package is published
- **WHEN** a release of a package is created
- **THEN** that package and its symbol package are pushed to nuget.org by the release workflow without any stored API key

#### Scenario: Unreleased packages are not pushed
- **WHEN** the release workflow runs for a release of one package
- **THEN** no other package is pushed

### Requirement: Package contents
Every package SHALL include the Patchbay icon, a README that renders on nuget.org, the Apache-2.0 license expression, a link to the repository, and a symbol package.

#### Scenario: Package page on nuget.org
- **WHEN** a user opens a Patchbay package on nuget.org
- **THEN** it shows the Patchbay icon, the package's README with its logo, and the Apache-2.0 license

#### Scenario: Debugging into the library
- **WHEN** a user steps into Patchbay code in a debugger
- **THEN** symbols and source link resolve to the matching commit in the Patchbay repository

### Requirement: Renamed predecessors point to their successor
A package that was published under an earlier name SHALL be marked deprecated on nuget.org with its Patchbay successor named as the alternative.

#### Scenario: Existing TurboModbus user
- **WHEN** a user views or restores the `TurboModbus` package
- **THEN** nuget.org and their IDE show it as deprecated, with `Patchbay.Modbus` as the suggested alternative

### Requirement: Host framework integrations ship as separate packages
A library's integration with a host framework such as ASP.NET Core SHALL ship as its own package named `Patchbay.<Library>.<Framework>`. The library's core package SHALL NOT reference that framework.

#### Scenario: Home Connect in a console app
- **WHEN** a user adds `Patchbay.HomeConnect` to a console app
- **THEN** the app does not pull in the ASP.NET Core shared framework

#### Scenario: Home Connect in an ASP.NET Core app
- **WHEN** a user needs the OAuth callback as an endpoint of their ASP.NET Core app
- **THEN** they add `Patchbay.HomeConnect.AspNetCore`, which depends on `Patchbay.HomeConnect` and is released under its own version and tag
