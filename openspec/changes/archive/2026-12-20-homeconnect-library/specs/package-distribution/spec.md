# Spec Delta

## ADDED Requirements

### Requirement: Host framework integrations ship as separate packages
A library's integration with a host framework such as ASP.NET Core SHALL ship as its own package named `Patchbay.<Library>.<Framework>`. The library's core package SHALL NOT reference that framework.

#### Scenario: Home Connect in a console app
- **WHEN** a user adds `Patchbay.HomeConnect` to a console app
- **THEN** the app does not pull in the ASP.NET Core shared framework

#### Scenario: Home Connect in an ASP.NET Core app
- **WHEN** a user needs the OAuth callback as an endpoint of their ASP.NET Core app
- **THEN** they add `Patchbay.HomeConnect.AspNetCore`, which depends on `Patchbay.HomeConnect` and is released under its own version and tag
