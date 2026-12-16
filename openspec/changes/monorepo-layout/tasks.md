# Tasks

## 1. Prepare

- [ ] 1.1 Create branch `monorepo` from `master`; verify `git status` is clean and the solution builds and tests pass in Release before any change
- [ ] 1.2 Record each library's resolved dependencies (`dotnet list package --include-transitive` per project in all three repos) into a scratch file for the later comparison; verify the file lists Akka.Streams 1.5.68 for all three

## 2. Restructure Eiscp into the monorepo layout

- [ ] 2.1 Rename `Patchbay.Eiscp.slnx` to `Patchbay.slnx` and update every reference (CI workflows, release config, docs); verify `dotnet build Patchbay.slnx` succeeds and `git grep "Patchbay.Eiscp.slnx"` finds nothing
- [ ] 2.2 Move the library README to `src/Patchbay.Eiscp/README.md` and write a family overview `README.md` at the root (logo, what Patchbay is, table of libraries with links); verify both render with working links on the branch's GitHub view or a local Markdown preview
- [ ] 2.3 Add `Directory.Build.props` with shared metadata (TFM, nullable, implicit usings, authors, license, icon, repository URL, symbols, source link, `IsPackable=false` default) and strip the duplicated settings from the Eiscp projects; verify a clean Release build and all tests pass
- [ ] 2.4 Add `Directory.Packages.props` with central package versions for every package the Eiscp projects use and remove `Version` from their `PackageReference`s; verify build/test pass and resolved versions match the record from 1.2
- [ ] 2.5 Move the `AddPackageReadme` target into `Directory.Build.targets`, generalised to any packable project and to `branding/<library>/logo.png`; move Eiscp's logo files to `branding/eiscp/`; verify `dotnet pack` of Eiscp yields a package whose README starts with the `raw.githubusercontent.com/.../branding/eiscp/logo.png` image and contains no HTML

## 3. Import Modbus with history

- [ ] 3.1 In a scratch clone of `C:\turbo\TurboModbus`, run `python -m git_filter_repo` to move `src/TurboModbus` to `src/Patchbay.Modbus`, `docs/` to `docs/modbus/`, and other root files to a holding folder `import/modbus/`, renaming tags with prefix `Patchbay.Modbus-`; verify `git log --stat` in the clone shows only rewritten paths
- [ ] 3.2 Merge the rewritten clone into `monorepo` with `--allow-unrelated-histories`; verify `git log --oneline -- src/Patchbay.Modbus` shows the original 15-commit history
- [ ] 3.3 Rename the project to `Patchbay.Modbus.csproj`, set package ID and root namespace `Patchbay.Modbus`, replace `TurboModbus` namespaces in code, add it to `Patchbay.slnx`, and move its settings onto the shared props; verify a clean Release build and `git grep -i turbomodbus -- src` finds nothing
- [ ] 3.4 Move Modbus's README into `src/Patchbay.Modbus/README.md` with the Patchbay logo block and updated install/usage names, and delete Modbus's own workflows, solution, release config and Turbo logos from `import/modbus/`; verify `dotnet pack` of Modbus yields `Patchbay.Modbus` with icon, README and license, and `import/modbus/` is gone

## 4. Import Midea with history

- [ ] 4.1 Same filter-repo rewrite for `C:\turbo\TurboMidea`: `src/TurboMidea` → `src/Patchbay.Midea`, `tests/TurboMidea.Tests` → `src/Patchbay.Midea.Tests`, `samples/TurboMidea.Sample` → `samples/Patchbay.Midea.Sample`, `docs/` → `docs/midea/`, rest → `import/midea/`, tags prefixed `Patchbay.Midea-`; verify `git log --stat` in the clone
- [ ] 4.2 Merge into `monorepo`; verify `git log --oneline -- src/Patchbay.Midea` shows the original history
- [ ] 4.3 Rename projects and namespaces to `Patchbay.Midea*`, add all three projects to `Patchbay.slnx`, move onto shared props and central versions; verify clean Release build, all Midea tests pass, and `git grep -i turbomidea -- src test samples` finds nothing
- [ ] 4.4 Move Midea's README to `src/Patchbay.Midea/README.md` with the Patchbay logo block, update the sample's Dockerfile and `docker-compose.yml` paths, delete `import/midea/`; verify `dotnet pack` yields `Patchbay.Midea` with icon, README and license, and `docker compose build` builds both sample images

## 5. Branding

- [ ] 5.1 Create `branding/modbus/` and `branding/midea/` (logo.svg, logo-dark.svg, logo.png) from the shared icon and stacked wordmark with accents `#e8770e` and `#8b5cf6`, text as paths; verify each renders correctly on light and dark backgrounds in an Inkscape export
- [ ] 5.2 Update the root README's library table and the family accent list in the docs; verify every logo link in all READMEs resolves to an existing file

## 6. Build, release and publish setup

- [ ] 6.1 Replace `ci.yml` with one job that restores, builds and tests `Patchbay.slnx` in Release; verify by running the same commands locally on a clean clone of the branch
- [ ] 6.2 Rewrite `release-please-config.json` and `.release-please-manifest.json` for three components (Eiscp 1.0.0, Modbus 0.1.0, Midea 0.1.0) with component tags and a `last-release-sha` per package; verify with a release-please dry run against the branch that the proposed next versions are Eiscp 1.0.x/1.1.0, Modbus 0.1.x/0.2.0, Midea 0.1.x/0.2.0 and nothing else
- [ ] 6.3 Rewrite `release.yml`: release-please job plus a matrix publish job over the released paths using `NuGet/login` and `--skip-duplicate`, checking release-please v5's documented outputs for the path-keyed names; verify the workflow passes `actionlint` (or a YAML lint) and that a local `dotnet pack` with the same arguments succeeds for each matrix entry

## 7. Docs site

- [ ] 7.1 Turn `docs/` into one VitePress site from Modbus's setup: family landing page, sections `/eiscp/`, `/modbus/`, `/midea/`, Patchbay logos and accents, base path `/Patchbay/`; Eiscp section from its README; verify `npm run build` in `docs/` succeeds with no dead-link warnings
- [ ] 7.2 Add `docs.yml` deploying the site to GitHub Pages on changes under `docs/`; verify with `npm run preview` locally that every section opens

## 8. Integration check

- [ ] 8.1 On a fresh clone of the branch: build and test `Patchbay.slnx` in Debug and Release, pack all three libraries, and compare resolved dependencies with the record from 1.2; verify no differences except the package/namespace renames
- [ ] 8.2 Check every package's contents (icon, README image URL, license, repository URL, symbols) and that `git log --follow` traces a Modbus and a Midea source file back through the rename to its original first commit
- [ ] 8.3 Write the user's manual steps into the PR description: rename the GitHub repo to `Patchbay`, update the trusted publishing policy to repo `Patchbay`, merge, then deprecate `TurboModbus` and archive `leberkas-org/TurboModbus` after the first `Patchbay.Modbus` release

## Workflow follow-up

- After merge and the first releases: deprecate `TurboModbus` on nuget.org with `Patchbay.Modbus` as alternative, archive the old repo with a pointer README, rename the local folder to `C:\turbo\Patchbay`.
- Archive this change once all packages have released from the monorepo.
