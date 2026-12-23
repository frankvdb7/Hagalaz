## 1. Planning and dependencies

- [x] 1.1 Audit all `Moq` references, record baseline test counts across the six affected projects, and create the OpenSpec change artifacts.
- [x] 1.2 Remove `Moq`, ensure `NSubstitute` 6.0.0, add `NSubstitute.Analyzers.CSharp` 1.0.17 (`PrivateAssets="all"`) in the six test projects, and regenerate their `packages.lock.json` files.

## 2. Migrate test projects

- [x] 2.1 Migrate `Hagalaz.Cache.Extensions.Tests` (1 file) and verify tests pass (baseline: 63/63).
- [x] 2.2 Migrate `Hagalaz.Game.Scripts.Tests` (3 files) and verify tests pass (baseline: 1124/1124).
- [x] 2.3 Migrate `Hagalaz.Services.Characters.Tests` (2 files) and verify unit tests pass and full project matches baseline (baseline: 43/52 in sandbox; 9 Docker tests).
- [x] 2.4 Migrate `Hagalaz.Services.Authorization.Tests` (6 files) and verify unit tests pass and full project matches baseline (baseline: 42/49 in sandbox; 7 DataProtection tests).
- [x] 2.5 Migrate `Hagalaz.Services.Contacts.Tests` (7 files) and verify tests pass (baseline: 51/51).
- [x] 2.6 Migrate `Hagalaz.Cache.Tests` (19 files), preserving strict `ICacheAPI` audits, sequences, disposal, and per-call factories, and verify tests pass (baseline: 769/769).

## 3. Solution verification and audits

- [x] 3.1 Verify locked restore (`dotnet restore --configfile NuGet.config --locked-mode`), confirm zero active `Moq` references in source and lock files, and confirm `NSubstitute` / analyzer stay test-only.
- [x] 3.2 Run full solution build and tests, validate analyzer warnings, run OpenSpec validation and `jscpd` duplication check, and inspect `git diff --check` / `git status`.

## Verification

- **Locked restore**: `dotnet restore Hagalaz.sln --configfile NuGet.config --locked-mode` exited 0 (run outside sandbox due to user `NuGet.Config` read restriction).
- **Moq & test-only audit**:
  - `git grep -n -i -w Moq` matched only binary images (`admin-orbit.png`, `wallpapers-4.jpg`).
  - `git grep -n '"Moq"' -- "*packages.lock.json"` returned zero matches.
  - `dotnet list Hagalaz.sln package --include-transitive` confirmed zero direct or transitive `Moq` references across the solution, and `NSubstitute` / `NSubstitute.Analyzers.CSharp` appear only in test projects.
- **Analyzer cleanup**: Fixed all 14 `NS4000` warnings flagged by `NSubstitute.Analyzers.CSharp` 1.0.17 (12 in `Hagalaz.Cache.Tests` and 2 in `Hagalaz.Services.Authorization.Tests`), fixed `CS8602`/`CS8604` warnings in migrated `Arg.Is` / `callInfo.Arg` lambdas, and scoped `#pragma warning disable CA2012` matching existing repository convention for NSubstitute `ValueTask` call specifications. Zero `NS*` warnings remain in any migrated project.
- **Test counts (baseline → after)**:
  - `Hagalaz.Cache.Extensions.Tests`: 63/63 → **63/63 passed**
  - `Hagalaz.Cache.Tests`: 769/769 → **769/769 passed**
  - `Hagalaz.Game.Scripts.Tests`: 1124/1124 → **1124/1124 passed**
  - `Hagalaz.Services.Contacts.Tests`: 51/51 → **51/51 passed**
  - `Hagalaz.Services.Authorization.Tests`: 42/49 in sandbox → **49/49 passed** (with DataProtection key-ring access)
  - `Hagalaz.Services.Characters.Tests`: 43/52 in sandbox → **43/52 passed** in sandbox (same 9 MySQL Testcontainers tests fail with `DockerUnavailableException`; Docker is not running in this environment)
- **Full solution build**: Every project except `Hagalaz.AppHost` built with 0 errors in sandbox (`Hagalaz.AppHost` requires `Aspire.AppHost.Sdk` resolution via user `NuGet.Config`, denied in sandbox).
- **OpenSpec & jscpd**:
  - `npx --yes @fission-ai/openspec@2.1.0 validate --all --strict --no-interactive`: 175 passed, 0 failed (before the checkbox-only update to this file).
  - `npx --yes jscpd@5.4.3 --config .jscpd.json`: 5,953 / 301,027 duplicated lines (**1.98%**, below the 2% threshold). Temporary `report/` removed.
- **Diff hygiene**: `git diff --check` passed; only the 6 test projects (6 `.csproj`, 6 `packages.lock.json`, 38 `.cs` files) and `openspec/changes/replace-moq-with-nsubstitute/` were modified. No production code was changed.
