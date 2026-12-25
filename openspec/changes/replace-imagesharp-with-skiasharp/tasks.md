# Tasks

## 1. Pre-Migration Baseline

- [x] 1.1 Run a scratch baseline harness against the unmodified ImageSharp code and local 742 `Cache/` to capture parity hashes (sprites, textures, HDR companions, `p11_full` glyph masks, item icons, model previews) and Release performance/memory metrics (`baseline-parity.json`, `baseline-benchmarks.txt`).

## 2. Core Cache Sprite Decoupling

- [x] 2.1 Remove `SixLabors.ImageSharp` from `Hagalaz.Cache.Abstractions` and replace `ISpriteType` with `Width`, `Height`, `IReadOnlyList<SpriteFrame> Frames` and `SpriteFrame` (packed `0xAARRGGBB`, straight alpha, row-major, documented ownership rules).
- [x] 2.2 Remove `SixLabors.ImageSharp` from `Hagalaz.Cache`, rewrite `SpriteType` (immutable, non-disposable) and `SpriteTypeCodec` (direct `int[]` decode/encode with bounds checks), update `SpriteTypeProvider`, and remove `ItemIconComposer` registration from `ServiceCollectionExtensions`.
- [x] 2.3 Remove relocated files (`TextureImageConverter.cs`, `TextureSource.cs`, `ItemIconComposer.cs`) from `Hagalaz.Cache/Logic/Rendering/` and rewrite `Hagalaz.Cache.Tests/SpriteTypeCodecTests.cs` plus edge-case and `SpriteFrame` ownership tests; verify `Hagalaz.Cache.Tests` passes without ImageSharp or SkiaSharp.

## 3. SkiaSharp Imaging Boundary in Cache Service

- [x] 3.1 Add `SkiaSharp` `4.159.0` and `SkiaSharp.NativeAssets.Linux.NoDependencies` `4.159.0` to `Hagalaz.Services.Cache.csproj`.
- [x] 3.2 Implement `Hagalaz.Services.Cache/Features/Rendering/CacheImageCodec.cs` with safe bulk pixel-to-PNG encoding, strict unpremultiplied `SKCodec` single-image decoding, and budgeted multi-frame compositing decoding.
- [x] 3.3 Move `TextureImageConverter`, `TextureSource`, and `ItemIconComposer` to `Hagalaz.Services.Cache/Features/Rendering/`, add `RenderingServiceCollectionExtensions.AddCacheRendering()`, and update `Program.cs`, `ItemIcons.cs` (`RendererVersion = "v2"`), `SpriteDefinitionsEndpoints.cs`, `EndpointErrors.cs`, `TextureEndpoints.cs` (`texture-png-v2`), `ModelCodecs.cs`, `ModelImages.cs`, and `ItemDefinitionEndpoints.cs`.

## 4. Lock Files, Dependency Checks, and Tests

- [x] 4.1 Regenerate committed NuGet lock files with `dotnet restore Hagalaz.sln --configfile NuGet.config --force-evaluate` and confirm `--locked-mode` succeeds.
- [x] 4.2 Add `Hagalaz.Cache.Tests/CacheDependencyBoundaryTests.cs` asserting zero `SixLabors.ImageSharp` across all lock files and confining `SkiaSharp` / native assets to `Hagalaz.Services.Cache`, `Hagalaz.Services.Cache.Tests`, and `Hagalaz.Benchmarks`.
- [x] 4.3 Update `Hagalaz.Services.Cache.Tests` to SkiaSharp, move rendering tests (`TextureImageConverterTests`, `TextureSourceTests`, `ItemIconComposerTests`) into `Hagalaz.Services.Cache.Tests/Features/Rendering/`, add format/multi-frame/invalid/truncated/oversized/unpremul/atomicity tests, and verify focused test runs pass.

## 5. Parity, Performance, Packaging, and CI Verification

- [x] 5.1 Re-run the parity harness on SkiaSharp against `Cache/` and verify zero unexpected pixel/HDR/glyph/icon/model diffs versus `baseline-parity.json` plus real 742 sprite round-trip parity.
- [x] 5.2 Re-run Release benchmarks on SkiaSharp and compare throughput, managed allocations, and process memory against `baseline-benchmarks.txt`.
- [x] 5.3 Publish `Hagalaz.Services.Cache`, `GameWorld`, `GameUpdate`, `Characters`, and `Contacts` to a temp directory and verify `.deps.json` and staged `plugins/Hagalaz.Game.Scripts/` outputs match the target dependency boundary.
- [x] 5.4 Publish `Hagalaz.Services.Cache` for `linux-x64` and run a smoke test inside `mcr.microsoft.com/dotnet/aspnet:10.0` (no extra system packages) confirming `libSkiaSharp.so` loads and PNG/GIF/HDR conversion work.
- [x] 5.5 Run `dotnet restore --locked-mode`, `dotnet build Hagalaz.sln --no-restore`, `dotnet test Hagalaz.sln --no-build --no-restore`, `openspec validate --all --strict --no-interactive`, and verify zero ImageSharp references and clean `git status`.
