## Why

The Hagalaz solution currently depends on two mocking libraries: Moq 4.20.72 across six test projects (38 C# test files) and NSubstitute 6.0.0/6.1.0 across the remaining test suites. Standardizing on NSubstitute removes the duplicate mocking dependency and keeps test patterns consistent (GitHub issue #734).

## What Changes

- Migrate all 38 C# files importing `Moq` across the six affected test projects (`Hagalaz.Cache.Tests`, `Hagalaz.Cache.Extensions.Tests`, `Hagalaz.Game.Scripts.Tests`, `Hagalaz.Services.Authorization.Tests`, `Hagalaz.Services.Characters.Tests`, and `Hagalaz.Services.Contacts.Tests`) to direct, idiomatic NSubstitute usage.
- Remove all `Moq` `PackageReference` entries and locked dependency graph entries from those six projects.
- Reuse the repository's existing `NSubstitute` 6.0.0 version where missing and add `NSubstitute.Analyzers.CSharp` 1.0.17 as a private test-only analyzer dependency in the six migrated test projects.
- Preserve existing test frameworks (xUnit/MSTest), assertions, coverage, call counts, negative paths, argument predicates, disposal guarantees, sequence behavior, async fault semantics, and strict `ICacheAPI` expectations.

### Non-Goals

- No production code changes, new mocking abstractions, compatibility adapters, shared mock factories, or generic strict-substitute frameworks.
- No unrelated dependency upgrades (including existing NSubstitute versions in untouched projects).
- No MassTransit-to-Wolverine messaging changes (#714) and no test deletions or disabling.

### Acceptance Criteria

- Zero active `Moq` namespaces, API calls, `PackageReference` entries, or direct/transitive resolved `Moq` entries remain in tracked source or lock files.
- `NSubstitute` and `NSubstitute.Analyzers.CSharp` remain test-only dependencies.
- All migrated tests retain equal or stronger assertions, address migration-related analyzer warnings without suppressing them, and match or exceed baseline test counts.
- Locked restore, solution build, affected tests, OpenSpec validation, and duplication checks pass (with any environmental limitations explicitly documented).

### Stop Conditions

- Pause and re-plan if `NSubstitute.Analyzers.CSharp` 1.0.17 produces widespread warnings in untouched files, if any concrete-class substitute fails construction or virtual interception, if concurrent `CacheApiSnapshotTests` flake, if `jscpd` reports new clones requiring restructuring, or if any production code change appears necessary.

## Capabilities

No specification changes. This is a test-only dependency standardization refactor.

## Impact

Affects only the six test projects listed above and their `packages.lock.json` files. No production projects, public contracts, or runtime/publish graphs change.
