using System;
using System.Collections.Generic;

namespace Hagalaz.Cache.Abstractions.Types
{
    /// <summary>
    /// Defines the contract for a library-independent cache sprite, consisting of shared canvas dimensions
    /// and one or more ordered pixel frames encoded as packed straight-alpha ARGB (<c>0xAARRGGBB</c>).
    /// </summary>
    public interface ISpriteType : IType
    {
        /// <summary>
        /// Gets the canvas width in pixels shared by every frame.
        /// </summary>
        int Width { get; }

        /// <summary>
        /// Gets the canvas height in pixels shared by every frame.
        /// </summary>
        int Height { get; }

        /// <summary>
        /// Gets the ordered list of frames belonging to this sprite.
        /// </summary>
        IReadOnlyList<SpriteFrame> Frames { get; }
    }

    /// <summary>
    /// Represents a single immutable sprite frame stored in row-major order (<c>y * Width + x</c>)
    /// as packed straight-alpha ARGB integers (<c>0xAARRGGBB</c>). Pixels outside the cache sub-rectangle
    /// are transparent (<c>0</c>).
    /// </summary>
    public sealed class SpriteFrame
    {
        private readonly int[] _pixels;

        /// <summary>
        /// Initializes a new <see cref="SpriteFrame"/> by copying <paramref name="pixels"/> into an owned buffer.
        /// Subsequent mutations to the caller's source buffer do not affect this frame.
        /// </summary>
        /// <param name="width">The frame width in pixels. Must be at least 1.</param>
        /// <param name="height">The frame height in pixels. Must be at least 1.</param>
        /// <param name="pixels">Row-major straight-alpha <c>0xAARRGGBB</c> pixels with length <c>width * height</c>.</param>
        public SpriteFrame(int width, int height, ReadOnlySpan<int> pixels)
        {
            ValidateDimensions(width, height, pixels.Length);
            Width = width;
            Height = height;
            _pixels = pixels.ToArray();
        }

        private SpriteFrame(int width, int height, int[] ownedPixels, bool takeOwnership)
        {
            _ = takeOwnership;
            Width = width;
            Height = height;
            _pixels = ownedPixels;
        }

        /// <summary>
        /// Wraps an already-allocated pixel buffer without copying. The caller transfers ownership to this
        /// frame and must not mutate <paramref name="ownedPixels"/> after calling this method.
        /// </summary>
        /// <param name="width">The frame width in pixels. Must be at least 1.</param>
        /// <param name="height">The frame height in pixels. Must be at least 1.</param>
        /// <param name="ownedPixels">Row-major straight-alpha <c>0xAARRGGBB</c> pixels with length <c>width * height</c>.</param>
        public static SpriteFrame FromOwnedBuffer(int width, int height, int[] ownedPixels)
        {
            ArgumentNullException.ThrowIfNull(ownedPixels);
            ValidateDimensions(width, height, ownedPixels.Length);
            return new SpriteFrame(width, height, ownedPixels, takeOwnership: true);
        }

        /// <summary>Gets the frame width in pixels.</summary>
        public int Width { get; }

        /// <summary>Gets the frame height in pixels.</summary>
        public int Height { get; }

        /// <summary>Gets a read-only view of the row-major packed <c>0xAARRGGBB</c> pixels.</summary>
        public ReadOnlyMemory<int> Pixels => _pixels;

        /// <summary>Gets the packed straight-alpha <c>0xAARRGGBB</c> pixel at (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public int this[int x, int y]
        {
            get
            {
                if ((uint)x >= (uint)Width)
                {
                    throw new ArgumentOutOfRangeException(nameof(x), x, $"X coordinate must be between 0 and {Width - 1}.");
                }

                if ((uint)y >= (uint)Height)
                {
                    throw new ArgumentOutOfRangeException(nameof(y), y, $"Y coordinate must be between 0 and {Height - 1}.");
                }

                return _pixels[y * Width + x];
            }
        }

        /// <summary>Packs straight-alpha RGB(A) channels into a <c>0xAARRGGBB</c> integer.</summary>
        public static int PackArgb(byte r, byte g, byte b, byte a = 255) => (a << 24) | (r << 16) | (g << 8) | b;

        private static void ValidateDimensions(int width, int height, int pixelLength)
        {
            if (width < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(width), width, "Sprite frame width must be at least 1 pixel.");
            }

            if (height < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "Sprite frame height must be at least 1 pixel.");
            }

            var expectedLength = checked(width * height);
            if (pixelLength != expectedLength)
            {
                throw new ArgumentException($"Pixel buffer length {pixelLength} does not match {width}x{height} ({expectedLength}).");
            }
        }
    }
}
