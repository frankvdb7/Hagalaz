# Design

## Ownership & Runtime Boundaries

- **`Hagalaz.Cache.Abstractions`**: owns `ISpriteType` and `SpriteFrame` (pure domain pixel data, zero imaging packages).
- **`Hagalaz.Cache`**: owns `SpriteType`, `SpriteTypeCodec`, and pure software geometry/rasterization (`AnimationFrameBuilder`, `ClientFont`, `ClientModelShading`, `ItemIconRenderer`, `ModelAssembler`, `ModelGeometryBuilder`, `ModelTextureCoordinates`). Zero imaging packages.
- **`Hagalaz.Services.Cache`**: single authoritative owner of standard image encoding/decoding and image-backed rendering (`CacheImageCodec`, `TextureImageConverter`, `TextureSource`, `ItemIconComposer`, `RenderingServiceCollectionExtensions`). It is the only production service referencing `SkiaSharp` and `SkiaSharp.NativeAssets.Linux.NoDependencies`.
- **Single error/validation owner**: `SpriteTypeCodec.ValidateFormatLimits` owns cache sprite dimension/frame-count bounds; `CacheImageCodec` enforces decoded pixel budgets before allocation and strict `SKCodecResult.Success` checks; `EndpointErrors` maps `NotSupportedException` / `InvalidDataException` to HTTP 422 and `ArgumentException` / `ArgumentOutOfRangeException` to HTTP 400.

## Sprite Data Representation & Ownership

- Channel layout: packed 32-bit straight-alpha ARGB (`0xAARRGGBB`), row-major (`y * Width + x`), matching `ItemIconRenderer`.
- `SpriteFrame` holds a private `readonly int[] _pixels` with `Width`, `Height`, `ReadOnlyMemory<int> Pixels`, indexer `this[int x, int y]`, and `PackArgb(r, g, b, a = 255)`.
  - `new SpriteFrame(width, height, ReadOnlySpan<int> pixels)` copies the input so callers cannot retain mutable aliases.
  - `SpriteFrame.FromOwnedBuffer(width, height, int[] ownedPixels)` transfers ownership without copying (used by `SpriteTypeCodec.Decode` and `CacheImageCodec.DecodeSpriteFrames` once decoding is complete).
- `SpriteType` is immutable and no longer implements `IDisposable`. `InsertFrame` and `ReplaceImage` are removed because neither has remaining production callers once `SpriteTypeCodec` and `SpriteDefinitionsEndpoints` build frames directly.
- `SpriteTypeCodec.Decode` validates trailer/header bounds and sub-rectangle bounds before indexing, decodes vertical or horizontal indices and optional alpha bytes straight into `int[]`, and wraps each buffer with `SpriteFrame.FromOwnedBuffer`.
- `SpriteTypeCodec.Encode` validates format limits and uniform frame dimensions, computes palette entries (reserved transparent index 0 plus up to 255 visible 24-bit RGB colors), detects partial alpha for the alpha plane flag, computes tight bounding boxes, and writes vertical pixel streams identically to the existing cache format.

## SkiaSharp Imaging Boundary (`CacheImageCodec`)

- Packages: `SkiaSharp 4.159.0` and `SkiaSharp.NativeAssets.Linux.NoDependencies 4.159.0` (MIT, targets `net10.0`, no `libfontconfig` dependency on Linux).
- **Encoding**: `EncodeArgbPng(ReadOnlySpan<int> argbPixels, int width, int height)` allocates a `SKBitmap` with `SKColorType.Bgra8888`, `SKAlphaType.Unpremul`, null color space, copies packed pixels via bulk `MemoryMarshal.Cast<byte, int>(bitmap.GetPixelSpan())` (no `unsafe` blocks, no per-pixel interop), and encodes via `SKPixmap.Encode(SKEncodedImageFormat.Png, 100)`.
- **Decoding**: `DecodeArgb` and `DecodeSpriteFrames` use `SKData.CreateCopy` + `SKCodec.Create` (never `SKBitmap.Decode`, which premultiplies alpha).
  - Target `SKImageInfo` uses `SKColorType.Bgra8888`, `SKAlphaType.Opaque` when source alpha is opaque and `SKAlphaType.Unpremul` otherwise, and null color space to avoid unintended ICC/sRGB conversions.
  - Format limits and total pixel budgets (`16 * 1024 * 1024` pixels) are validated from `codec.Info` and `Math.Max(1, codec.FrameCount)` before allocating pixel buffers.
  - Every `codec.GetPixels` call must return `SKCodecResult.Success` (`IncompleteInput` and all other codes throw `InvalidDataException`).
  - For multi-frame codecs (`codec.FrameCount > 1`), each frame checks `frameInfo.RequiredFrame`, copies the required prior decoded frame buffer when `>= 0`, and decodes with `new SKCodecOptions(i, frameInfo.RequiredFrame)`.
  - All native objects (`SKData`, `SKCodec`, `SKBitmap`, `SKPixmap`) are deterministically disposed with `using`.
- **ETag / Cache Validators**: `ItemIcons.RendererVersion` bumps from `"v1"` to `"v2"` and `TextureEndpoints` ETag prefix bumps from `"texture-png-v1"` to `"texture-png-v2"` because PNG encoder output bytes differ between ImageSharp and SkiaSharp. `ItemIconComposer.SourceIndexes` order `[19, 16, 7, 8, 13, 9, 26]` is preserved.

## Rejected Simpler/Alternative Designs

- **Replacing ImageSharp with SkiaSharp inside `Hagalaz.Cache.Abstractions` / `Hagalaz.Cache`**: rejected because it keeps propagating a graphics library (now with native binaries) to `GameWorld`, `GameUpdate`, `Game.Scripts`, `Characters`, and `Contacts`.
- **Creating a new `Hagalaz.Cache.Rendering` class library project**: rejected under YAGNI because `Hagalaz.Services.Cache` is the only production consumer of standard image decoding/encoding and image-backed rendering.
- **Hiding SkiaSharp via `PrivateAssets` / `ExcludeAssets` or adding an `IImageBackend` abstraction**: rejected because it masks dependency leaks instead of fixing ownership and adds speculative indirection with no second backend.
- **Using `SKBitmap.Decode` directly**: rejected because it premultiplies alpha and alters RGB values on transparent/semi-transparent pixels needed by `alphaMode == 0` textures and HDR companions.

## Open Questions

None that block implementation; multi-frame `Unpremul` behavior for animated WebP and exact 742 texture format coverage will be verified in Steps 1 and 4 against real fixtures.
