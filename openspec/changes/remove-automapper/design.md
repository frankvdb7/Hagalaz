## Context

AutoMapper is used in three services (`Hagalaz.Services.Contacts`, `Hagalaz.Services.Characters`, and `Hagalaz.Services.GameWorld`), with shared type converters in `Hagalaz.AutoMapper` (`IntTypeConverter`, `LongTypeConverter` using `Convert.ToInt32`/`Convert.ToInt64`).

## Decisions

1. **Per-service explicit static helpers and direct initializers**:
   - One-off mappings use constructors, object initializers, or private methods.
   - Reused mappings within a service live in small, internal static classes owned by that service/feature.
   - No shared mapping project, generic interface, or DI registration is introduced.

2. **EF Core projections**:
   - Replace `_mapper.ProjectTo<T>()` with explicit LINQ `.Select(...)` expressions (or shared `Expression<Func<TEntity, TDto>>` where genuinely reused) to keep filtering, ordering, paging, and column selection server-side.
   - Where unsigned-to-signed overflow checks (`checked(...)` / `Convert.ToInt32` / `Convert.ToInt64`), string CSV parsing (`StringUtilities.Select*FromString`), or `.AfterMap(...)` collection mutations (`SlayerMasterTable`, `FishingSpotTable`) cannot execute in SQL, project only the required raw columns in SQL and perform the checked conversion/parsing/table construction in memory.

3. **In-place updates on tracked entities**:
   - `UpdateCharacterRequestConsumer` mutates tracked EF Core entities via explicit `Apply(dto, entity)` methods that preserve identity (`MasterId`, `Id`, `ContainerType`) and navigation properties, as well as all `checked(...)` conversions and `CultureInfo.InvariantCulture` formatting.

4. **Cache definition copying**:
   - Add `protected ItemType(IItemType source)` and `protected NpcType(INpcType source)` copy constructors in `Hagalaz.Cache.Types`, copying all interface properties plus concrete preserved/opcode payloads when the source is `ItemType`/`NpcType`.
   - Add `public ItemDefinition(IItemType source)` and `public NpcDefinition(INpcType source)` in `Hagalaz.Services.GameWorld.Data.Model`, initializing server-side defaults and setting `DisplayName = source.Name` for NPCs.
   - Overlay database entity fields explicitly in `ItemStore`, `ItemDefinitionProvider`, `NpcDefinitionStore`, and `NpcDefinitionProvider`.

5. **NuGet and lock file cleanup**:
   - Delete `Hagalaz.AutoMapper` and remove its entry from `Hagalaz.sln`.
   - Regenerate lock files with `dotnet restore --configfile NuGet.config --force-evaluate` and confirm with `--locked-mode`.
   - Avoid introducing duplication (`jscpd`) or compiler warnings on changed lines.

## Risks / Trade-offs

- Checked casts inside EF Core expressions may fail translation; projecting raw scalar columns and converting in memory guarantees both SQL execution and overflow safety.
- `DrawProjectileUpdate` intentionally swaps `AdjustFromFlyingHeight` and `AdjustToFlyingHeight` in the existing `RegionProfile`; explicit mapping preserves that exact existing behavior.
- Existing `NpcDefinitionStore` and `ItemStore` database overlay logic is preserved verbatim.
