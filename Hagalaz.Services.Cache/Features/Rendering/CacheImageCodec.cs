using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Logic.Codecs;
using SkiaSharp;

namespace Hagalaz.Services.Cache.Features.Rendering;

/// <summary>
/// CPU-only SkiaSharp encoding and unpremultiplied decoding shared by Cache Service image endpoints and texture conversion.
/// </summary>
internal static class CacheImageCodec
{
    /// <summary>Maximum decoded pixel count allowed across all frames of an uploaded sprite image (64 MiB ARGB).</summary>
    internal const long MaxDecodedSpritePixels = 16L * 1024 * 1024;

    /// <summary>Maximum decoded pixel count allowed for a single texture or HDR companion image (64 MiB ARGB).</summary>
    internal const long MaxDecodedTexturePixels = 16L * 1024 * 1024;

    /// <summary>
    /// Encodes packed straight-alpha <c>0xAARRGGBB</c> row-major pixels as a lossless RGBA PNG without color-space conversion.
    /// </summary>
    internal static byte[] EncodeArgbPng(ReadOnlySpan<int> argbPixels, int width, int height)
    {
        if (width < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "Image width must be at least 1 pixel.");
        }

        if (height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "Image height must be at least 1 pixel.");
        }

        var expectedLength = checked(width * height);
        if (argbPixels.Length != expectedLength)
        {
            throw new ArgumentException($"Pixel buffer length {argbPixels.Length} does not match {width}x{height} ({expectedLength}).", nameof(argbPixels));
        }

        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var bitmap = new SKBitmap(info);
        var destinationBytes = bitmap.GetPixelSpan();
        var rowBytes = bitmap.RowBytes;
        var expectedRowBytes = checked(width * 4);

        if (BitConverter.IsLittleEndian && rowBytes == expectedRowBytes)
        {
            argbPixels.CopyTo(MemoryMarshal.Cast<byte, int>(destinationBytes));
        }
        else
        {
            for (var y = 0; y < height; y++)
            {
                var sourceRow = argbPixels.Slice(y * width, width);
                var destinationRow = destinationBytes.Slice(y * rowBytes, expectedRowBytes);
                for (var x = 0; x < width; x++)
                {
                    var argb = sourceRow[x];
                    var offset = x * 4;
                    destinationRow[offset] = (byte)argb;
                    destinationRow[offset + 1] = (byte)(argb >> 8);
                    destinationRow[offset + 2] = (byte)(argb >> 16);
                    destinationRow[offset + 3] = (byte)(argb >>> 24);
                }
            }
        }

        using var pixmap = bitmap.PeekPixels() ?? throw new InvalidOperationException("Failed to access bitmap pixels for PNG encoding.");
        using var encoded = pixmap.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("Failed to encode image as PNG.");
        return encoded.ToArray();
    }

    /// <summary>
    /// Decodes a single standard image into row-major straight-alpha <c>0xAARRGGBB</c> pixels without color-space conversion.
    /// Rejects empty, unsupported, oversized, and incomplete/truncated inputs.
    /// </summary>
    internal static (int Width, int Height, int[] Argb) DecodeArgb(ReadOnlySpan<byte> data, long maxPixels = MaxDecodedTexturePixels)
    {
        if (data.IsEmpty)
        {
            throw new InvalidDataException("Image data is empty.");
        }

        using var skData = SKData.CreateCopy(data);
        using var codec = SKCodec.Create(skData)
            ?? throw new InvalidDataException("Unsupported or invalid image format.");

        var info = codec.Info;
        if (info.Width < 1 || info.Height < 1)
        {
            throw new InvalidDataException($"Image dimensions {info.Width}x{info.Height} are invalid.");
        }

        if ((long)info.Width * info.Height > maxPixels)
        {
            throw new InvalidDataException($"Image dimensions {info.Width}x{info.Height} exceed the decoded pixel budget of {maxPixels} pixels.");
        }

        var alphaType = info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Unpremul;
        var targetInfo = new SKImageInfo(info.Width, info.Height, SKColorType.Bgra8888, alphaType);
        var pixels = new int[checked(info.Width * info.Height)];
        DecodeIntoBuffer(codec, targetInfo, pixels, options: null);
        return (info.Width, info.Height, pixels);
    }

    /// <summary>
    /// Decodes all frames of a standard image (including animated GIF/WebP compositing) into immutable straight-alpha
    /// <see cref="SpriteFrame"/> instances. Validates sprite format limits and total pixel budget before allocation.
    /// </summary>
    internal static (int Width, int Height, SpriteFrame[] Frames) DecodeSpriteFrames(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            throw new InvalidDataException("Image data is empty.");
        }

        using var skData = SKData.CreateCopy(data);
        using var codec = SKCodec.Create(skData)
            ?? throw new InvalidDataException("Unsupported or invalid image format.");

        var info = codec.Info;
        var rawFrameCount = codec.FrameCount;
        var frameCount = Math.Max(1, rawFrameCount);
        SpriteTypeCodec.ValidateFormatLimits(info.Width, info.Height, frameCount);

        var totalPixels = (long)info.Width * info.Height * frameCount;
        if (totalPixels > MaxDecodedSpritePixels)
        {
            throw new ArgumentOutOfRangeException(
                nameof(data),
                totalPixels,
                $"Decoded sprite pixel budget exceeds {MaxDecodedSpritePixels} pixels ({info.Width}x{info.Height}x{frameCount}).");
        }

        var pixelCount = checked(info.Width * info.Height);
        if (rawFrameCount <= 1)
        {
            var alphaType = info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Unpremul;
            var targetInfo = new SKImageInfo(info.Width, info.Height, SKColorType.Bgra8888, alphaType);
            var pixels = new int[pixelCount];
            DecodeIntoBuffer(codec, targetInfo, pixels, options: null);
            return (info.Width, info.Height, [SpriteFrame.FromOwnedBuffer(info.Width, info.Height, pixels)]);
        }

        var decodedBuffers = new int[frameCount][];
        var frames = new SpriteFrame[frameCount];
        for (var i = 0; i < frameCount; i++)
        {
            if (!codec.GetFrameInfo(i, out var frameInfo))
            {
                throw new InvalidDataException($"Failed to read metadata for image frame {i}.");
            }

            if (frameInfo.RequiredFrame < -1 || frameInfo.RequiredFrame >= i)
            {
                throw new InvalidDataException($"Image frame {i} references an invalid prior frame ({frameInfo.RequiredFrame}).");
            }

            var buffer = new int[pixelCount];
            if (frameInfo.RequiredFrame >= 0)
            {
                Array.Copy(decodedBuffers[frameInfo.RequiredFrame], buffer, pixelCount);
            }

            var alphaType = frameInfo.RequiredFrame == -1 && frameInfo.AlphaType == SKAlphaType.Opaque
                ? SKAlphaType.Opaque
                : SKAlphaType.Unpremul;
            var targetInfo = new SKImageInfo(info.Width, info.Height, SKColorType.Bgra8888, alphaType);
            var options = new SKCodecOptions(i, frameInfo.RequiredFrame);
            DecodeIntoBuffer(codec, targetInfo, buffer, options);

            decodedBuffers[i] = buffer;
            frames[i] = SpriteFrame.FromOwnedBuffer(info.Width, info.Height, buffer);
        }

        return (info.Width, info.Height, frames);
    }

    private static void DecodeIntoBuffer(SKCodec codec, SKImageInfo targetInfo, int[] destination, SKCodecOptions? options)
    {
        var rowBytes = checked(targetInfo.Width * 4);
        if (BitConverter.IsLittleEndian)
        {
            InvokeGetPixels(codec, targetInfo, destination, rowBytes, options);
            return;
        }

        var bytes = new byte[checked(rowBytes * targetInfo.Height)];
        if (options is { } bigEndianOptions && bigEndianOptions.PriorFrame >= 0)
        {
            for (var i = 0; i < destination.Length; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4, 4), destination[i]);
            }
        }

        InvokeGetPixels(codec, targetInfo, bytes, rowBytes, options);
        for (var i = 0; i < destination.Length; i++)
        {
            destination[i] = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(i * 4, 4));
        }
    }

    private static void InvokeGetPixels(SKCodec codec, SKImageInfo targetInfo, object pinnedArray, int rowBytes, SKCodecOptions? options)
    {
        var handle = GCHandle.Alloc(pinnedArray, GCHandleType.Pinned);
        try
        {
            var result = options is { } codecOptions
                ? codec.GetPixels(targetInfo, handle.AddrOfPinnedObject(), rowBytes, codecOptions)
                : codec.GetPixels(targetInfo, handle.AddrOfPinnedObject());
            if (result != SKCodecResult.Success)
            {
                throw new InvalidDataException($"Failed to decode image ({result}).");
            }
        }
        finally
        {
            handle.Free();
        }
    }
}
