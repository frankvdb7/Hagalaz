## Why

The Hagalaz solution currently relies on AutoMapper 16.2.0 and the shared `Hagalaz.AutoMapper` project across `Hagalaz.Services.Contacts`, `Hagalaz.Services.Characters`, and `Hagalaz.Services.GameWorld` (plus their test projects and EF Core `ProjectTo<T>()` queries). Removing AutoMapper replaces implicit, reflection-driven mapping with ordinary, strongly typed C# code that is easier to read, debug, review, and maintain (GitHub issue #713).

## What Changes

- Replace all AutoMapper profiles, `IMapper` injections, and `ProjectTo<T>()` queries across `Hagalaz.Services.Contacts`, `Hagalaz.Services.Characters`, and `Hagalaz.Services.GameWorld` with explicit C# constructors, object initializers, small static mapping helpers owned by the service or feature, and explicit EF Core LINQ `.Select(...)` projections.
- Add copy constructors on `Hagalaz.Cache.Types.ItemType` and `Hagalaz.Cache.Types.NpcType` (and corresponding constructors on `ItemDefinition` and `NpcDefinition`) so cache-to-definition mapping preserves all cache fields cleanly without AutoMapper.
- Remove all AutoMapper `PackageReference` entries, `Hagalaz.AutoMapper` project references, the `Hagalaz.AutoMapper` project itself, and its solution entry.
- Regenerate NuGet lock files and verify locked restore with zero direct or transitive AutoMapper references remaining.
- Replace AutoMapper configuration-only mapping tests with focused behavior tests for nontrivial mappings and update test setups to remove `IMapper`.
- Update active documentation that references AutoMapper `ItemProfile`; retain historical records unchanged.

### Non-Goals

- No replacement mapping framework, source generator, runtime registry, reflection-based mapper, generic `IMapper` abstraction, or mapping DI service.
- No unrelated domain redesign, DTO consolidation, service-boundary changes, or saga removal/redesign (#500 and #501).
- No speculative abstractions or mechanical wrapper classes.

### Acceptance Criteria

- All production mappings use plain, explicit C# with zero replacement mapping packages or DI abstractions.
- Zero active `AutoMapper`, `IMapper`, `AddAutoMapper`, `CreateMap`, `ProjectTo`, or obsolete mapping profile/configuration references remain in source, project files, solution files, or `packages.lock.json`.
- Existing observable behavior is preserved, including checked numeric conversions (`uint`/`ulong` overflow semantics), nested collections, item container partitioning, character hydration/persistence fields, cache definition precedence, contacts settings, map/region updates, and protocol/message payloads.
- Database projections execute server-side using EF Core without premature materialization or unnecessary full-entity fetches.
- Locked restore, full solution build, tests (including relevant integration tests), OpenSpec validation, and duplication checks pass.

## Capabilities

No specification changes. This is an internal mapping implementation refactor preserving existing observable behavior.

## Impact

Affects `Hagalaz.Cache` (copy constructors), `Hagalaz.Services.Contacts`, `Hagalaz.Services.Characters`, `Hagalaz.Services.GameWorld`, their test projects, `Hagalaz.AutoMapper` (removed), `Hagalaz.sln`, NuGet lock files, and `docs/revision-742/reference/deep-item-relationships.md`.
