## Context

Auditing `fe933cce` confirmed 38 C# test files using `Moq` 4.20.72 across six test projects:
- `Hagalaz.Cache.Extensions.Tests` (1 file)
- `Hagalaz.Game.Scripts.Tests` (3 files, already references `NSubstitute` 6.0.0)
- `Hagalaz.Services.Characters.Tests` (2 files)
- `Hagalaz.Services.Authorization.Tests` (6 files)
- `Hagalaz.Services.Contacts.Tests` (7 files)
- `Hagalaz.Cache.Tests` (19 files, already references `NSubstitute` 6.0.0)

`NSubstitute` 6.0.0 is already cached and used in the repository; `NSubstitute.Analyzers.CSharp` 1.0.17 is added with `PrivateAssets="all"` to catch misconfigured substitutes at build time.

## Goals / Non-Goals

Keep test code direct and readable using standard NSubstitute APIs. Avoid introducing any shared helper, wrapper, or strict-substitute framework, and keep production code untouched.

## Decisions

1. **Direct NSubstitute 6.0.0 + analyzer 1.0.17**: Add `NSubstitute` 6.0.0 only to the four migrated projects that do not yet reference it, remove `Moq` from all six, and add `NSubstitute.Analyzers.CSharp` 1.0.17 as a private test-only dependency in all six. Keep existing NSubstitute versions untouched elsewhere (including 6.1.0 in `Hagalaz.Game.Common.Tests`).
2. **Strict `ICacheAPI` contracts**: `TypeMutatorTests`, `MapWorldMapRefresherTests`, and `RegionMapArchiveTests` previously used `MockBehavior.Strict`. Each local fake implements `IDisposable`, is bound with `using var` in every test, and audits `ReceivedCalls()` in `Dispose()` so unexpected operations or out-of-contract index/file arguments fail even on throwing paths. Nullable lookups (such as `GetEntry`) explicitly return `null` to prevent NSubstitute auto-substitution.
3. **Sequences**: Convert `SetupSequence` to multi-argument `.Returns(...)` (with per-call lambda factories where exceptions or fresh instances are required) and assert exact call counts (`Received(n)`) so NSubstitute's repeat-last-value behavior after exhaustion cannot hide unexpected calls.
4. **Async faults and `ValueTask` factories**: Preserve asynchronous faults using `Task.FromException` / `ValueTask.FromException` rather than synchronous `throw`, and return fresh `ValueTask` instances from lambda factories so repeated awaits do not reuse a consumed `ValueTask`.
5. **Callback overrides and concrete-class substitutes**: Use `.Returns(callInfo => ...)` (not `When.Do`) where individual tests override a default callback (e.g., `IOpenIddictService.DispatchAsync` in `SignInUserRequestConsumerTests`). Substitute concrete ASP.NET Core Identity and OpenIddict managers directly with valid constructor arguments and confirm virtual interception and clean analyzer results.

## Risks / Trade-offs

- **Auto-substitution of unconfigured interface returns**: Explicitly return `null` where tests represent absent entries (`IReferenceTable.GetEntry`, etc.).
- **Nested substitute configuration under concurrency**: In `CacheApiSnapshotTests.CacheApiFixture`, return real `ReferenceTableEntry` objects instead of configuring nested substitute entries inside concurrent `ReadReferenceTable` callbacks.
- **Duplicate-code CI gate (`jscpd@5.4.3`)**: Keep edits minimal and idiomatic without copy-pasting boilerplate blocks.
- **Environment limits**: In the Windows sandbox, 7 DataProtection integration tests in `Hagalaz.Services.Authorization.Tests` fail with `UnauthorizedAccessException`, and 9 MySQL Testcontainers tests in `Hagalaz.Services.Characters.Tests` require Docker. Record baseline vs post-migration counts clearly.

## Migration Plan

Migrate and verify project by project, keeping `packages.lock.json` updated only for the six affected projects. Reverting the commit restores the previous Moq setup if needed.
