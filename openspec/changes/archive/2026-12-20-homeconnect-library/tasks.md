# Tasks

## 1. Prepare

- [x] 1.1 Confirm `xunit-v3-mtp` is applied and `monorepo-layout` is archived; verify `openspec list --specs` lists `package-distribution` and `dotnet test --solution Patchbay.slnx -c Release` passes on `master`
- [x] 1.2 Create branch `homeconnect` from `master` and add `.env` and `**/.tokens/` to the root `.gitignore`; verify `git check-ignore samples/x/.env samples/x/.tokens/token.json` reports both as ignored

## 2. Import

- [x] 2.1 Copy the tracked files of `C:\turbo\TurboHomeConnect` with the path mappings from the design, leaving out `.github/`, root build files, `nuget.config` and `docs/superpowers/`; verify only the mapped paths were added, `git grep -i -E "client_?secret|refresh_token\"\s*:"` on them finds no real values, and the untracked leftovers from the old working tree (`Caching/`, `HomeConnectOAuthExtensions.cs`, …) are not present

## 3. Rename and join the build

- [x] 3.1 Rename the library project to `Patchbay.HomeConnect.csproj`, set package ID and root namespace, replace `TurboHomeConnect` namespaces, remove settings covered by the shared props and the `Microsoft.AspNetCore.App` reference, and add it to `Patchbay.slnx`; verify it builds in Release (the endpoints file is excluded until 4.1) and `git grep -i turbohomeconnect -- src/Patchbay.HomeConnect` finds nothing
- [x] 3.2 Rename the test project to `Patchbay.HomeConnect.Tests`, move it to `xunit.v3.mtp-v2`, `Akka.TestKit.Xunit` and `Shouldly` with versions in `Directory.Packages.props`, and add it to `Patchbay.slnx`; verify all 20 existing tests pass under `dotnet test --solution Patchbay.slnx -c Release`

## 4. ASP.NET Core package

- [x] 4.1 Create `src/Patchbay.HomeConnect.AspNetCore` (packable, `FrameworkReference` to `Microsoft.AspNetCore.App`, reference to the core project), move `HomeConnectOAuthEndpoints.cs` into it with namespace `Patchbay.HomeConnect.AspNetCore`, and add it to `Patchbay.slnx`; verify the core project's `obj/project.assets.json` has no `Microsoft.AspNetCore.App` entry
- [x] 4.2 Add a test in `Patchbay.HomeConnect.Tests` that maps the callback on a `WebApplication` test host, hits it with a code and state, and awaits the receiver; verify it passes
- [x] 4.3 Write a short `README.md` for the AspNetCore package that points to the main package docs; verify `dotnet pack` of it yields `Patchbay.HomeConnect.AspNetCore` with icon, README, license and a dependency on `Patchbay.HomeConnect`

## 5. Sample

- [x] 5.1 Rename the sample to `samples/Patchbay.HomeConnect.Sample`, reference both packages' projects, move `.env.example` next to it, update its Dockerfile paths, and add it to `Patchbay.slnx`; verify the solution builds in Release
- [x] 5.2 Add a `homeconnect-sample` service to the root `docker-compose.yml` (port 5099, `env_file` from the sample folder, token volume) and delete `import/homeconnect/`; verify `docker compose build homeconnect-sample` succeeds

## 6. Docs and branding

- [x] 6.1 Create `branding/homeconnect/` (logo.svg, logo-dark.svg, logo.png) with accent `#14b8a6` from the shared icon and stacked wordmark, and add the `homeconnect` accent block to `docs/.vitepress/theme/custom.css`; verify the logos render on light and dark backgrounds
- [x] 6.2 Write `src/Patchbay.HomeConnect/README.md` from the old README with the Patchbay logo block, `HttpClient` instead of TurboHTTP, and a note on the AspNetCore package; verify `dotnet pack` yields `Patchbay.HomeConnect` with icon, README and license, and `git grep -i -E "turbohttp|ITurboHttpClient|TurboClientOptions" -- src docs samples` finds nothing
- [x] 6.3 Add the `docs/homeconnect/` section (getting started, usage patterns, OAuth with both callback options, builder reference) to the VitePress nav and the NuGet links in `config.ts`, and add HomeConnect rows to the root `README.md` library table; verify `npm run build` in `docs/` succeeds with no dead links

## Workflow follow-up

- After the first `Patchbay.HomeConnect` release: deprecate `TurboHomeConnect` on nuget.org with `Patchbay.HomeConnect` as the alternative, naming `Patchbay.HomeConnect.AspNetCore` in the deprecation message.
- Archive `Leberkas-org/TurboHomeConnect` with a README pointing to the Patchbay repo.
