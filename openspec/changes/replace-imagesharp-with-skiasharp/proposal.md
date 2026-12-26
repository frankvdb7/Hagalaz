# Proposal

## Why

`SixLabors.ImageSharp` (3.1.12) is currently referenced by both `Hagalaz.Cache.Abstractions` and `Hagalaz.Cache` because `ISpriteType` exposes ImageSharp types directly and image conversion lives inside the core cache assembly. That leaks an image-processing library transitively into `GameWorld`, `GameUpdate`, `Game.Scripts`, `Characters`, `Contacts`, and other services that never decode or encode standard image formats.

## What Changes

Replace `SixLabors.ImageSharp` with `SkiaSharp` (`4.159.0`) and `SkiaSharp.NativeAssets.Linux.NoDependencies` (`4.159.0`, MIT) and isolate all standard image encoding/decoding to `Hagalaz.Services.Cache`:

- **BREAKING (internal cache contract)**: Replace `ISpriteType.Image`, `ISpriteType.InsertFrame`, and `ISpriteType`'s `IDisposable` inheritance in `Hagalaz.Cache.Abstractions` with canvas dimensions (`Width`, `Height`) and an ordered list of library-independent `SpriteFrame` pixel buffers using packed straight-alpha `0xAARRGGBB` row-major `int[]` layout.
- Rewrite `SpriteType` and `SpriteTypeCodec` to read and write the revision-742 sprite format directly against `SpriteFrame` buffers without image-library objects or cloning.
- Move the three image-coupled rendering classes (`TextureImageConverter`, `TextureSource`, `ItemIconComposer`) from `Hagalaz.Cache/Logic/Rendering/` into `Hagalaz.Services.Cache/Features/Rendering/` alongside a narrowly scoped internal `CacheImageCodec` backed by SkiaSharp `SKCodec`.
- Keep pure cache definitions, geometry assembly, font rendering, and software rasterization (`AnimationFrameBuilder`, `ClientFont`, `ClientModelShading`, `ItemIconRenderer`, `ModelAssembler`, `ModelGeometryBuilder`, `ModelTextureCoordinates`) in `Hagalaz.Cache`.
- Update `Hagalaz.Services.Cache` endpoints (`ItemIcons`, `SpriteDefinitionsEndpoints`, `TextureEndpoints`, `EndpointErrors`, model endpoints) to use `CacheImageCodec` and bump image validator versions (`ItemIcons.RendererVersion` to `"v2"`, texture ETag prefix to `"texture-png-v2"`).
- Remove all `SixLabors.ImageSharp` package references and usages, regenerate committed NuGet lock files, and add a dependency-boundary regression test.

## Capabilities

### New Capabilities

- `cache-sprite-and-imaging-boundary`: Library-independent cache sprite pixel representation and codec semantics, imaging dependency isolation across the solution and plugin outputs, and standard image upload/export validation and multi-frame handling at the Cache Service boundary.

### Modified Capabilities

- `texture-contracts`: Retain existing material/HDR DTOs and texture PNG behavior while specifying pixel/alpha/HDR parity across the decoder migration and strict decoder failure handling.

## Non-Goals

- No general-purpose imaging framework, interchangeable image backend, factory, or new graphics engine.
- No separate imaging class library project beyond `Hagalaz.Services.Cache`, since it is the only production service with imaging consumers.
- No changes to the RuneScape 742 cache format, software rasterizer algorithms, frontend contracts, or unrelated projects.
- No custom PNG decoder/encoder, GPU rendering dependency, or unrelated optimizations.

## Reuse

- Reuse existing packed `0xAARRGGBB` straight-alpha row-major `int[]` pixel convention from `ItemIconRenderer`.
- Reuse `Hagalaz.Services.Cache` as the single production imaging/rendering boundary and its existing `EndpointErrors` / `RenderedImageResponse` / `TypeMutator<ISpriteType>` mechanisms.
- Reuse `SkiaSharp` `SKCodec` for CPU-only unpremultiplied decoding and multi-frame compositing, and `SkiaSharp.NativeAssets.Linux.NoDependencies` so Linux containers require no extra system packages.

## Acceptance Criteria

- Zero `SixLabors.ImageSharp` package, namespace, or runtime dependencies remain in the repository's source, project, or lock files.
- `SkiaSharp` and its native assets appear only in `Hagalaz.Services.Cache`, `Hagalaz.Services.Cache.Tests`, and `Hagalaz.Benchmarks` — never in `Hagalaz.Cache.Abstractions`, `Hagalaz.Cache`, `GameWorld`, `GameUpdate`, `Game.Scripts` plugin output, `Characters`, or `Contacts`.
- Revision-742 sprite corpus round-trip and pixel parity checks pass across single/multi-frame sprites, offsets, transparent and partial alpha, opaque black, horizontal/vertical storage flags, and palette limits.
- Texture alpha modes, HDR companion math, `p11_full` glyph masks, item icons, and model preview decoded pixel outputs match the pre-migration ImageSharp baseline.
- Sprite import/export tests cover supported formats, animated multi-frame images, invalid/truncated inputs, oversized dimensions/pixel budget, palette rejection, and failure atomicity.
- Published artifacts and a bare `mcr.microsoft.com/dotnet/aspnet:10.0` Linux container smoke test succeed cleanly.
- Benchmarks compare throughput, managed allocations, and process memory against the ImageSharp baseline with no unexplained material regression.

## Stop Conditions

- Real 742 cache textures or HDR companions contain an image format SkiaSharp `SKCodec` cannot decode with pixel parity.
- Animated GIF or WebP multi-frame decoding fails or loses fidelity under unpremultiplied `SKCodec` decoding.
- `SkiaSharp.NativeAssets.Linux.NoDependencies 4.159.0` fails to load on `mcr.microsoft.com/dotnet/aspnet:10.0`.
- Benchmarks show a material regression that cannot be resolved cleanly within this design.

## Impact

- Projects modified: `Hagalaz.Cache.Abstractions`, `Hagalaz.Cache`, `Hagalaz.Cache.Tests`, `Hagalaz.Services.Cache`, `Hagalaz.Services.Cache.Tests`, and regenerated `packages.lock.json` files across referencing projects.
- Public internal contracts changed: `ISpriteType`, `SpriteType`, `SpriteFrame` (new), `TextureImageConverter` / `TextureSource` / `ItemIconComposer` relocated to `Hagalaz.Services.Cache.Features.Rendering`.
- External HTTP contracts preserved: Cache Studio routes, DTO shapes, status codes, headers, and ETag semantics remain compatible (validator version prefixes bumped).
