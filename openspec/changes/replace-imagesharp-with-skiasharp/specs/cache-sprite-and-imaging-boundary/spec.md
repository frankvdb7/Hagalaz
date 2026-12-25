## ADDED Requirements

### Requirement: Library-independent cache sprite representation
Core cache sprite contracts (`ISpriteType`, `SpriteFrame`, `SpriteType`, `SpriteTypeCodec`) SHALL represent canvas dimensions and ordered pixel frames using packed straight-alpha ARGB (`0xAARRGGBB`) row-major integer buffers without exposing or depending on any external graphics library or `IDisposable` native handles.

#### Scenario: Sprite round-trip preserves semantic pixels
- **WHEN** a single-frame or multi-frame sprite containing offsets, transparent RGB pixels, partial alpha, opaque black, horizontal/vertical storage flags, or up to 255 visible RGB colors is encoded and decoded
- **THEN** the decoded sprite restores identical canvas dimensions, frame count, frame order, and straight-alpha ARGB pixel values (with fully transparent pixels without an alpha plane restored as `0`)

#### Scenario: Frame ownership prevents accidental aliasing
- **WHEN** a `SpriteFrame` is constructed from a caller-owned `ReadOnlySpan<int>`
- **THEN** mutating the caller's source buffer afterwards does not alter the frame's pixel data

#### Scenario: Codec enforces cache bounds and format limits
- **WHEN** decoding receives truncated data, zero dimensions, or an out-of-bounds sub-rectangle offset, or encoding receives dimensions/frame counts above `65535`, mismatched frame dimensions, or more than 255 visible RGB colors
- **THEN** the codec throws a descriptive validation or data exception without returning partial sprite data

### Requirement: Imaging dependency isolation
`SixLabors.ImageSharp` SHALL NOT be referenced directly or transitively by any project in the solution. `SkiaSharp` and its native runtime assets SHALL be confined strictly to imaging/rendering consumers (`Hagalaz.Services.Cache`, `Hagalaz.Services.Cache.Tests`, and `Hagalaz.Benchmarks`).

#### Scenario: Non-imaging services exclude graphics libraries
- **WHEN** solution lock files, core cache assemblies, published service `.deps.json` manifests, and staged `Hagalaz.Game.Scripts` plugin outputs are inspected
- **THEN** zero `SixLabors.ImageSharp` references appear anywhere, and zero `SkiaSharp` or `libSkiaSharp` references appear in `Hagalaz.Cache.Abstractions`, `Hagalaz.Cache`, `Hagalaz.Services.GameWorld`, `Hagalaz.Services.GameUpdate`, `Hagalaz.Game.Scripts`, `Hagalaz.Services.Characters`, or `Hagalaz.Services.Contacts`

### Requirement: Standard image upload and export validation at Cache Service
The Cache Service sprite image endpoints SHALL decode supported standard image formats (including animated multi-frame images with frame compositing) using straight alpha, validate limits before allocating full pixel buffers, and reject invalid or oversized uploads atomically.

#### Scenario: Multi-frame animated sprite upload
- **WHEN** a valid animated GIF or animated WebP containing multiple frames is uploaded to replace a sprite
- **THEN** every composited frame is persisted in order with matching canvas dimensions and straight-alpha pixels and can be exported individually as PNG

#### Scenario: Invalid, truncated, oversized, or high-color upload leaves cache unchanged
- **WHEN** an upload is corrupt, truncated, exceeds `65535` pixels per dimension, exceeds the decoded pixel budget, or contains more than 255 visible RGB colors
- **THEN** the endpoint returns the appropriate HTTP `400` or `422` error and neither the sprite archive nor its reference table is modified
