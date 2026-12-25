## 1. Branch and OpenSpec Setup
- [x] 1.1 Create branch `refactor/remove-automapper` from `main`
- [x] 1.2 Create OpenSpec change artifacts under `openspec/changes/remove-automapper/`
- [x] 1.3 Validate OpenSpec change artifact

## 2. Migrate Hagalaz.Services.Contacts
- [x] 2.1 Replace AutoMapper usage in `CharacterService`, `ContactService`, and Contacts consumers with explicit LINQ projections and static mapping helpers
- [x] 2.2 Remove `AddAutoMapper` and `AssertConfigurationIsValid` from `Program.cs`, delete `Profiles/`, and remove AutoMapper references from `.csproj`
- [x] 2.3 Update Contacts tests and replace configuration-only `MappingTests.cs` with focused behavior tests
- [x] 2.4 Verify `dotnet test Hagalaz.Services.Contacts.Tests/Hagalaz.Services.Contacts.Tests.csproj`

## 3. Migrate Hagalaz.Services.Characters
- [x] 3.1 Add explicit read/write mapping helpers preserving checked conversions, null handling, container partitioning, and tracked entity mutation semantics
- [x] 3.2 Replace AutoMapper usage in `CharacterService`, `GetCharacterRequestConsumer`, `UpdateCharacterRequestConsumer`, `GetAllCharacterStatisticsQueryConsumer`, and `GetCharacterStatisticsQueryConsumer`
- [x] 3.3 Remove `AddAutoMapper` and `AssertConfigurationIsValid` from `Program.cs`, delete `Profiles/`, and remove AutoMapper references from `.csproj`
- [x] 3.4 Update Characters tests and replace configuration-only `MappingTests.cs` with focused behavior tests
- [x] 3.5 Verify `dotnet test Hagalaz.Services.Characters.Tests/Hagalaz.Services.Characters.Tests.csproj` (46/46 unit tests passed; 11 Docker/Testcontainers integration tests skipped/failed on this host due to unavailable Docker daemon)

## 4. Migrate Hagalaz.Services.GameWorld
- [x] 4.1 Add copy constructors to `ItemType`, `NpcType`, `ItemDefinition`, and `NpcDefinition`, and update `ItemStore`, `NpcDefinitionStore`, `ItemDefinitionProvider`, and `NpcDefinitionProvider`
- [x] 4.2 Replace AutoMapper usage for character hydration/dehydration/persistence/admission, contacts, map regions/updates, world info/status, and all gameplay/skill/shop/music/minigame/lodestone services
- [x] 4.3 Remove `AddAutoMapper` and `IMapper` from `Startup.cs` and `Program.cs`, delete `Profiles/`, and remove AutoMapper references from `.csproj`
- [x] 4.4 Update GameWorld unit/integration tests and `GroundItemPickupTests`, and replace configuration-only mapping tests with focused behavior tests
- [x] 4.5 Verify affected test projects (`GameWorld.Tests`, `Game.Scripts.Tests`, `Cache.Tests` passed; `GameWorld.IntegrationTests` compiled cleanly — 60 Docker/Testcontainers tests could not run on this host due to unavailable Docker daemon)

## 5. Remove Hagalaz.AutoMapper and Clean Up Dependencies
- [x] 5.1 Remove `Hagalaz.AutoMapper` from `Hagalaz.sln` and delete the project directory
- [x] 5.2 Regenerate NuGet lock files and verify `--locked-mode` restore
- [x] 5.3 Update active documentation referencing AutoMapper `ItemProfile`
- [x] 5.4 Confirm zero active AutoMapper references remain in code, project files, solution, and lock files

## 6. Final Verification
- [x] 6.1 Run full solution build with CI flags and confirm no warnings on changed lines
- [x] 6.2 Run full solution tests (23/27 test projects passed; 4 Testcontainers/MySQL projects failed solely with `DockerUnavailableException` — Docker daemon unavailable on this host)
- [x] 6.3 Run OpenSpec strict validation and `jscpd` duplication check
- [x] 6.4 Mark all tasks complete and review `git status` and `git diff --stat`
