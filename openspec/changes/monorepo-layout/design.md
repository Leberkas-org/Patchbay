# Design

## Context

Three repos, same stack (net10.0, Akka.Streams 1.5.68), different setups:

| | Patchbay.Eiscp (this repo) | TurboModbus | TurboMidea |
|---|---|---|---|
| History | 21 commits, tag `v1.0.0` | 15 commits, tag `TurboModbus-v0.1.0` | 12 commits, local tag `v0.1.0` |
| Remote | `Leberkas-org/Patchbay.Eiscp` | `leberkas-org/TurboModbus` | none |
| NuGet | `Patchbay.Eiscp` 1.0.0 | `TurboModbus` 0.1.0 | not published |
| Tests | 2 test projects | none | 1 test project (`tests/`) |
| Release | release-please + trusted publishing | release-please + tag push + `NUGET_API_KEY` | release-please + tag push + `NUGET_API_KEY` |
| Docs | README only | VitePress → GitHub Pages | VitePress → GitHub Pages |
| Branding | `branding/` (Patchbay) | own Turbo logos in repo root and `docs/public` | none |

The Eiscp library builds a code generator project first and includes its output (see `src/Patchbay.Eiscp/Patchbay.Eiscp.csproj`); its relative paths stay valid as long as `src/Patchbay.Eiscp` and `src/Patchbay.Eiscp.Generator` stay siblings. The package README is produced at pack time by the `AddPackageReadme` target in that csproj.

## Goals / Non-Goals

**Goals:**
- `git log` and `git blame` keep working on every moved file, including history from before the move.
- A contributor clones one repo, opens `Patchbay.slnx`, and builds and tests everything with one command.
- Adding a fourth library later means adding folders and one entry in the release config, nothing else.

**Non-Goals:**
- Any change to library behaviour or public type names (beyond namespaces).
- Writing missing Modbus tests; that belongs to the change that moves Modbus onto the base library.
- Unifying the libraries' APIs; that is the base-library change.

## Decisions

### Repository layout

```
Patchbay.slnx
Directory.Build.props        shared project + package metadata
Directory.Build.targets      pack-time package README (generalised from Eiscp)
Directory.Packages.props     central package versions
branding/                    shared icon; branding/<library>/ logo + logo-dark (+ PNG)
docs/                        one VitePress site: /eiscp/, /modbus/, /midea/
src/Patchbay.Eiscp/          + README.md (package README)
src/Patchbay.Eiscp.Generator/
src/Patchbay.Modbus/         + README.md
src/Patchbay.Midea/          + README.md
src/Patchbay.<Library>.Tests/
samples/Patchbay.<Library>.<Sample>/
README.md                    family overview, links to each library
```

Test projects sit next to their project in `src/` as `<Project>.Tests`; Eiscp's `test/` and Midea's `tests/` folders are folded into `src/`. Each library's README lives in its project folder so it is versioned with the code; the root README becomes an overview. *Alternative*: keep one README per library at the root (`README.Modbus.md`): rejected, it separates docs from code and clutters the root.

### Importing history: rewrite paths, then merge

For each of TurboModbus and TurboMidea: clone to a scratch folder, run `git filter-repo` (installed as `python -m git_filter_repo`) to move every file into its target folder and rename tags with a `Patchbay.<Library>-` prefix, then `git merge --allow-unrelated-histories` into this repo. Renames to `Patchbay.*` (folders, project files, namespaces) follow as normal commits, so `git log --follow` traces through them.

*Alternatives*: `git subtree add` keeps original SHAs but leaves paths unrewritten in history, so `git log -- src/Patchbay.Modbus` stops at the merge; plain copy loses history. Both rejected against the goal above. The cost of filter-repo is that imported commits get new SHAs; acceptable since both repos are small and TurboMidea was never shared.

### Shared build settings

`Directory.Build.props` sets target framework, nullable, implicit usings, authors, license expression, icon, repository URL, symbol packages and source link for every project; `IsPackable` defaults to false and only the three library projects opt in. `Directory.Packages.props` turns on central package management with one version per dependency (Akka.Streams 1.5.68 today). The `AddPackageReadme` target moves from the Eiscp csproj to `Directory.Build.targets` and works for any packable project: it reads the project's `README.md`, replaces the leading `<p align="center">…</p>` logo block with a Markdown image of `branding/<library>/logo.png` on `raw.githubusercontent.com`, and packs the result.

### Releases: release-please manifest mode, one component per library

`release-please-config.json` lists `src/Patchbay.Eiscp`, `src/Patchbay.Modbus` and `src/Patchbay.Midea` as packages with `component` = package ID, `include-component-in-tag: true`, release type `simple`. A commit counts towards a package when it touches that package's folder. Versions are passed to `dotnet pack` from release-please's outputs, so no `<Version>` lives in any csproj.

Starting versions in `.release-please-manifest.json`: Eiscp `1.0.0`, Modbus `0.1.0`, Midea `0.1.0`. Release-please looks for the previous release by component tag; Eiscp's `v1.0.0` does not match `Patchbay.Eiscp-v1.0.0`. For the first monorepo release each package gets a `last-release-sha` in the config (the commit of its last release, or the import merge for Midea), removed once each package has released from the monorepo. *Alternative*: retag `v1.0.0` as `Patchbay.Eiscp-v1.0.0`: simpler, but release-please also matches GitHub releases by name, so both would need changing; `last-release-sha` is the documented route.

### Publishing: one workflow, a matrix over released packages

`release.yml` keeps the release-please job and replaces the Eiscp-only publish job with a matrix job over the released paths (release-please's `paths_released` output, JSON). Each matrix leg packs one project, logs in with `NuGet/login` and pushes it. The nuget.org trusted publishing policy is per account and names repo + workflow file, so one policy (`Leberkas-org` / `Patchbay` / `release.yml`) covers all packages, including new IDs.

### Accent colours

Eiscp `#47aef8` (blue, unchanged), Modbus `#e8770e` (orange), Midea `#8b5cf6` (purple). Each library gets `branding/<library>/logo.svg`, `logo-dark.svg` and `logo.png` built from the shared icon and the stacked wordmark, with the protocol word in its accent. The shared icon stays blue-plugged for all packages so the family reads as one on nuget.org.

### Docs

One VitePress project in `docs/`, built from Modbus's setup (the more complete one), with a top-level section per library and a landing page for the family. Deployed to GitHub Pages from this repo by `docs.yml`, triggered by changes under `docs/`. Eiscp's section starts from its README content. Modbus's LikeC4 architecture model moves along unchanged under `docs/modbus/`.

## Risks / Trade-offs

- [First release-please run computes wrong versions or changelogs after the tag format change] → `last-release-sha` per package; run release-please once on the branch in dry-run (`release-please release-pr --dry-run`) before merging and check the proposed versions.
- [Trusted publishing policy still names `Patchbay.Eiscp` after the repo rename] → updating the policy is an explicit manual task before the first release; the publish job fails loudly (no package pushed) if it is missed.
- [TurboModbus users don't notice the rename] → nuget.org deprecation with alternative package, and an archived GitHub repo whose README points to the new location.
- [Central package management changes resolved versions] → compare `dotnet list package` output per project before and after; build and test must pass unchanged.
- [Samples' Dockerfiles and compose files break with moved paths] → build both sample images in the verification task.
- [filter-repo rewrites more than intended] → it runs on throwaway clones only; this repo is touched only by the final merge, on a branch.

## Migration Plan

1. Do all work on a branch `monorepo` in this repo; `master` stays releasable.
2. Import Modbus, then Midea; after each import, build and test the whole solution.
3. Switch build, release and docs setup; verify with a local pack of all three packages and a release-please dry run.
4. User actions, in order: rename GitHub repo to `Patchbay`; update the nuget.org trusted publishing policy; merge the branch.
5. After the first release of `Patchbay.Modbus`: deprecate `TurboModbus` on nuget.org; archive `leberkas-org/TurboModbus` with a pointer README.
6. Rename the local folder `C:\turbo\TurboEISCP` to `C:\turbo\Patchbay` (outside any running session).

Rollback before step 4: delete the branch. After the merge: the old repos stay intact until step 5, so a revert of the merge commit restores the single-library state.

## Open Questions

- Whether Modbus's extra logo variants (`logo_square`, `logo_wide`) are used anywhere outside the repo (e.g. a social preview); if so, Patchbay equivalents are made in the branding task.
