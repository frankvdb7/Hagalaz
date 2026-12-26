using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Extensions;
using Hagalaz.Cache.Types;

namespace Hagalaz.Cache.Logic.Codecs
{
    public class SpriteTypeCodec : ISpriteTypeCodec
    {
        public ISpriteType Decode(int id, MemoryStream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            if (stream.Length < 7)
            {
                throw new InvalidDataException($"Sprite {id} stream is truncated ({stream.Length} bytes).");
            }

            /* find the size of this sprite set */
            stream.Position = stream.Length - 2;
            var size = stream.ReadUnsignedShort() & 0xFFFF;

            var metadataPosition = stream.Length - (long)size * 8 - 7;
            if (metadataPosition < 0)
            {
                throw new InvalidDataException($"Sprite {id} metadata offset is out of range.");
            }

            /* read the width, height and palette size */
            stream.Position = metadataPosition;
            var width = stream.ReadUnsignedShort() & 0xFFFF;
            var height = stream.ReadUnsignedShort() & 0xFFFF;
            var paletteLength = stream.ReadUnsignedByte() + 1;

            if (width < 1 || height < 1)
            {
                throw new InvalidDataException($"Sprite {id} has invalid canvas dimensions {width}x{height}.");
            }

            /* read the offsets and dimensions of the individual sprites */
            var offsetsX = ReadShorts(stream, size);
            var offsetsY = ReadShorts(stream, size);
            var subWidths = ReadShorts(stream, size);
            var subHeights = ReadShorts(stream, size);

            /* read the palette */
            var palettePosition = metadataPosition - (long)(paletteLength - 1) * 3;
            if (palettePosition < 0)
            {
                throw new InvalidDataException($"Sprite {id} palette offset is out of range.");
            }

            stream.Position = palettePosition;
            var palette = new int[paletteLength];
            palette[0] = 0; /* transparent colour (black) */
            for (var index = 1; index < palette.Length; index++)
            {
                palette[index] = stream.ReadMedInt();
            }

            if (size == 0)
            {
                return new SpriteType(id, width, height);
            }

            /* read the pixels themselves directly into row-major straight-alpha 0xAARRGGBB buffers */
            stream.Position = 0;
            var frames = new SpriteFrame[size];
            var canvasPixels = checked(width * height);
            for (var i = 0; i < size; i++)
            {
                var subWidth = subWidths[i];
                var subHeight = subHeights[i];
                var offsetX = offsetsX[i];
                var offsetY = offsetsY[i];
                if (subWidth > 0 && subHeight > 0 && ((long)offsetX + subWidth > width || (long)offsetY + subHeight > height))
                {
                    throw new InvalidDataException(
                        $"Sprite {id} frame {i} sub-rectangle ({offsetX}, {offsetY}, {subWidth}x{subHeight}) exceeds canvas {width}x{height}.");
                }

                var flags = (SpriteType.Flags)stream.ReadUnsignedByte();
                var isVertical = flags.HasFlag(SpriteType.Flags.Vertical);
                var hasAlpha = flags.HasFlag(SpriteType.Flags.Alpha);
                var pixels = new int[canvasPixels];

                var outerLength = isVertical ? subWidth : subHeight;
                var innerLength = isVertical ? subHeight : subWidth;

                if (hasAlpha)
                {
                    for (var outer = 0; outer < outerLength; outer++)
                    {
                        for (var inner = 0; inner < innerLength; inner++)
                        {
                            var x = isVertical ? outer : inner;
                            var y = isVertical ? inner : outer;
                            var color = palette[stream.ReadUnsignedByte()];
                            pixels[(y + offsetY) * width + (x + offsetX)] = color;
                        }
                    }

                    for (var outer = 0; outer < outerLength; outer++)
                    {
                        for (var inner = 0; inner < innerLength; inner++)
                        {
                            var x = isVertical ? outer : inner;
                            var y = isVertical ? inner : outer;
                            var alpha = stream.ReadUnsignedByte();
                            pixels[(y + offsetY) * width + (x + offsetX)] |= alpha << 24;
                        }
                    }
                }
                else
                {
                    for (var outer = 0; outer < outerLength; outer++)
                    {
                        for (var inner = 0; inner < innerLength; inner++)
                        {
                            var x = isVertical ? outer : inner;
                            var y = isVertical ? inner : outer;
                            var paletteIndex = stream.ReadUnsignedByte();
                            var color = palette[paletteIndex];
                            pixels[(y + offsetY) * width + (x + offsetX)] = paletteIndex == 0
                                ? 0
                                : unchecked((int)0xFF000000) | color;
                        }
                    }
                }

                frames[i] = SpriteFrame.FromOwnedBuffer(width, height, pixels);
            }

            return new SpriteType(id, width, height, frames);
        }

        public MemoryStream Encode(ISpriteType instance)
        {
            ArgumentNullException.ThrowIfNull(instance);
            ValidateFormatLimits(instance.Width, instance.Height, instance.Frames.Count);
            foreach (var frame in instance.Frames)
            {
                if (frame.Width is < 1 or > ushort.MaxValue || frame.Height is < 1 or > ushort.MaxValue)
                {
                    throw new ArgumentOutOfRangeException(nameof(instance), "Sprite frame dimensions must be between 1 and 65535 pixels.");
                }

                if (frame.Width != instance.Width || frame.Height != instance.Height)
                {
                    throw new IOException("All frames must have the same dimensions!");
                }
            }

            using var pixelDataStream = new MemoryStream();
            using var paletteDataStream = new MemoryStream();
            using var metaDataStream = new MemoryStream();

            const int maxPaletteEntries = byte.MaxValue + 1;
            var palette = new List<int> { 0 };
            var paletteMap = new Dictionary<int, byte>();
            var hasAlpha = false;

            foreach (var frame in instance.Frames)
            {
                var pixels = frame.Pixels.Span;
                for (var i = 0; i < pixels.Length; i++)
                {
                    var argb = pixels[i];
                    var alpha = (byte)(argb >>> 24);
                    if (alpha != 0 && alpha != 255)
                    {
                        hasAlpha = true;
                    }

                    if (alpha == 0)
                    {
                        continue;
                    }

                    var color = argb & 0x00FFFFFF;
                    if (!paletteMap.ContainsKey(color))
                    {
                        if (palette.Count == maxPaletteEntries)
                        {
                            throw new ArgumentException(
                                $"Sprite images support at most {maxPaletteEntries - 1} visible RGB colors plus the reserved transparent entry ({maxPaletteEntries} palette entries total).",
                                nameof(instance));
                        }

                        var paletteIndex = (byte)palette.Count;
                        palette.Add(color);
                        paletteMap.Add(color, paletteIndex);
                    }
                }
            }

            var frameCount = instance.Frames.Count;
            var offsetsX = new int[frameCount];
            var offsetsY = new int[frameCount];
            var subWidths = new int[frameCount];
            var subHeights = new int[frameCount];
            var canvasWidth = instance.Width;
            var canvasHeight = instance.Height;

            for (var i = 0; i < frameCount; i++)
            {
                var pixels = instance.Frames[i].Pixels.Span;
                var (minX, minY, subWidth, subHeight) = GetBoundingBox(pixels, canvasWidth, canvasHeight);
                offsetsX[i] = minX;
                offsetsY[i] = minY;
                subWidths[i] = subWidth;
                subHeights[i] = subHeight;

                var flags = SpriteType.Flags.Vertical;
                if (hasAlpha)
                {
                    flags |= SpriteType.Flags.Alpha;
                }

                pixelDataStream.WriteByte((byte)flags);

                for (var x = 0; x < subWidth; x++)
                {
                    for (var y = 0; y < subHeight; y++)
                    {
                        var argb = pixels[(y + minY) * canvasWidth + (x + minX)];
                        var alpha = (byte)(argb >>> 24);
                        pixelDataStream.WriteByte(alpha == 0 ? (byte)0 : paletteMap[argb & 0x00FFFFFF]);
                    }
                }

                if (hasAlpha)
                {
                    for (var x = 0; x < subWidth; x++)
                    {
                        for (var y = 0; y < subHeight; y++)
                        {
                            var argb = pixels[(y + minY) * canvasWidth + (x + minX)];
                            pixelDataStream.WriteByte((byte)(argb >>> 24));
                        }
                    }
                }
            }

            for (var i = 1; i < palette.Count; i++)
            {
                paletteDataStream.WriteMedInt(palette[i]);
            }

            metaDataStream.WriteShort(canvasWidth);
            metaDataStream.WriteShort(canvasHeight);
            metaDataStream.WriteByte(palette.Count - 1);

            foreach (var val in offsetsX) metaDataStream.WriteShort(val);
            foreach (var val in offsetsY) metaDataStream.WriteShort(val);
            foreach (var val in subWidths) metaDataStream.WriteShort(val);
            foreach (var val in subHeights) metaDataStream.WriteShort(val);

            var finalStream = new MemoryStream();
            pixelDataStream.Position = 0;
            paletteDataStream.Position = 0;
            metaDataStream.Position = 0;

            pixelDataStream.CopyTo(finalStream);
            paletteDataStream.CopyTo(finalStream);
            metaDataStream.CopyTo(finalStream);

            finalStream.WriteShort(frameCount);
            finalStream.Position = 0;
            return finalStream;
        }

        public static void ValidateFormatLimits(int width, int height, int frameCount)
        {
            ValidateFormatLimit(width, "Sprite width", " pixels");
            ValidateFormatLimit(height, "Sprite height", " pixels");
            ValidateFormatLimit(frameCount, "Sprite frame count", null);
        }

        private static void ValidateFormatLimit(
            int value,
            string label,
            string? unit,
            [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (value is < 1 or > ushort.MaxValue)
            {
                throw new ArgumentOutOfRangeException(paramName, value, $"{label} must be between 1 and {ushort.MaxValue}{unit}.");
            }
        }

        private static int[] ReadShorts(MemoryStream stream, int count)
        {
            var values = new int[count];
            for (var i = 0; i < count; i++)
            {
                values[i] = stream.ReadUnsignedShort() & 0xFFFF;
            }

            return values;
        }

        private static (int MinX, int MinY, int Width, int Height) GetBoundingBox(ReadOnlySpan<int> pixels, int width, int height)
        {
            var minX = width;
            var minY = height;
            var maxX = 0;
            var maxY = 0;

            for (var y = 0; y < height; y++)
            {
                var rowOffset = y * width;
                for (var x = 0; x < width; x++)
                {
                    if ((pixels[rowOffset + x] >>> 24) != 0)
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (minX > maxX || minY > maxY)
            {
                return (0, 0, 0, 0);
            }

            return (minX, minY, maxX - minX + 1, maxY - minY + 1);
        }
    }
}
