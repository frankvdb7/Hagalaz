using System;
using System.Collections.Generic;
using System.Linq;
using Hagalaz.Cache.Abstractions.Types;

namespace Hagalaz.Cache.Types
{
    /// <summary>
    /// Immutable cache sprite holding shared canvas dimensions and one or more straight-alpha ARGB frames.
    /// </summary>
    public class SpriteType : ISpriteType
    {
        /// <summary>
        /// Per-frame storage flags in the revision-742 sprite format.
        /// </summary>
        [Flags]
        public enum Flags : byte
        {
            /// <summary>Pixels are stored column-major (x outer, y inner) rather than row-major.</summary>
            Vertical = 0x01,

            /// <summary>A separate alpha byte plane follows the palette indices.</summary>
            Alpha = 0x02
        }

        /// <inheritdoc />
        public int Id { get; }

        /// <inheritdoc />
        public int Width { get; }

        /// <inheritdoc />
        public int Height { get; }

        /// <inheritdoc />
        public IReadOnlyList<SpriteFrame> Frames { get; }

        /// <summary>
        /// Initializes a 1×1 transparent <see cref="SpriteType"/>.
        /// </summary>
        /// <param name="id">The sprite identifier.</param>
        public SpriteType(int id)
            : this(id, 1, 1)
        {
        }

        /// <summary>
        /// Initializes a single-frame transparent <see cref="SpriteType"/> of the specified canvas size.
        /// </summary>
        /// <param name="id">The sprite identifier.</param>
        /// <param name="width">The canvas width in pixels.</param>
        /// <param name="height">The canvas height in pixels.</param>
        public SpriteType(int id, int width, int height)
        {
            if (width < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(width), width, "Sprite width must be at least 1 pixel.");
            }

            if (height < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "Sprite height must be at least 1 pixel.");
            }

            Id = id;
            Width = width;
            Height = height;
            Frames = Array.AsReadOnly([SpriteFrame.FromOwnedBuffer(width, height, new int[checked(width * height)])]);
        }

        /// <summary>
        /// Initializes a <see cref="SpriteType"/> from one or more uniformly sized frames.
        /// </summary>
        /// <param name="id">The sprite identifier.</param>
        /// <param name="width">The shared canvas width in pixels.</param>
        /// <param name="height">The shared canvas height in pixels.</param>
        /// <param name="frames">The ordered non-empty frame list.</param>
        public SpriteType(int id, int width, int height, IReadOnlyList<SpriteFrame> frames)
        {
            ArgumentNullException.ThrowIfNull(frames);
            if (width < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(width), width, "Sprite width must be at least 1 pixel.");
            }

            if (height < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "Sprite height must be at least 1 pixel.");
            }

            if (frames.Count == 0)
            {
                throw new ArgumentException("Sprite must contain at least one frame.", nameof(frames));
            }

            var copy = frames.ToArray();
            for (var i = 0; i < copy.Length; i++)
            {
                var frame = copy[i] ?? throw new ArgumentException($"Sprite frame at index {i} is null.", nameof(frames));
                if (frame.Width != width || frame.Height != height)
                {
                    throw new ArgumentException($"Sprite frame at index {i} dimensions {frame.Width}x{frame.Height} do not match canvas {width}x{height}.", nameof(frames));
                }
            }

            Id = id;
            Width = width;
            Height = height;
            Frames = Array.AsReadOnly(copy);
        }
    }
}
