# Spec Delta

## ADDED Requirements

### Requirement: Sample container images follow their library's release
A sample that is published as a container image SHALL be built and pushed to the GitHub container registry by the release workflow only when its library is released. The image SHALL be tagged with that library's version, its major.minor version and `latest`, and SHALL be built from the release tag.

#### Scenario: E3dc release
- **WHEN** `Patchbay.E3dc` 1.2.0 is released
- **THEN** `ghcr.io/leberkas-org/e3dc-dashboard` is pushed with the tags `1.2.0`, `1.2` and `latest`, built from the `Patchbay.E3dc-v1.2.0` tag

#### Scenario: Another library is released
- **WHEN** only `Patchbay.Eiscp` is released
- **THEN** no dashboard image is built or pushed
