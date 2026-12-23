# Tasks

## 1. Poll API

- [x] 1.1 Add `IPoll<T>`, `PollResult<T>` and `PollOptions` to `src/Patchbay` with XML docs, and verify `dotnet build Patchbay.slnx -c Release` passes with no new warnings
- [x] 1.2 Add the `Poll` extension on `IPatchbayConnection<TCommand, TEvent>` with the loop from design.md, and verify a test in `src/Patchbay.Tests` shows two polls on one in-memory connection each receiving only their own results
- [x] 1.3 Cover the connection-state behaviour with tests against the in-memory transport: no calls while disconnected, exactly one call right after reconnecting, first call as soon as a poll started during connecting is connected; verify they pass with `dotnet test --project src/Patchbay.Tests`
- [x] 1.4 Cover call behaviour with tests: a slow call never overlaps the next, a failed call is delivered as a failed result and the poll continues; verify they pass
- [x] 1.5 Cover stopping with tests: disposing a poll cancels its running call and completes its reader without error, disposing the connection stops all its polls, an unread poll keeps only the newest results; verify they pass
- [x] 1.6 Verify a poll works on a connection that also has a `RequestTracker` (call through `SendAsync`, tracker still receives every event), with a test

## 2. Documentation

- [x] 2.1 Add `docs/guide/polling.md` (start a poll, read results, tiers, stopping) and link it in the guide sidebar in `docs/.vitepress/config.ts`; add the page's example to `src/Patchbay.Tests/DocsExampleTests.cs`; verify the test passes, `npm run build` in `docs/` succeeds and the page shows in the sidebar
- [x] 2.2 Add a polling entry to `src/Patchbay/CHANGELOG.md` only if release-please does not generate it from the commit; verify the commit subject is a `feat(patchbay):` line

## Workflow follow-up

- Move `Patchbay.Modbus` onto `PatchbayConnection` in its own change, then turn its `Poll` into a wrapper over this one.
- Archive this change after `Patchbay` is released with polling.
