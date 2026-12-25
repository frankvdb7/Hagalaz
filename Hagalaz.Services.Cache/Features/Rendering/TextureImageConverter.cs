using System;

namespace Hagalaz.Services.Cache.Features.Rendering;

public static class TextureImageConverter
{
    public sealed record HdrImage(int Width, int Height, float[] Rgba);

    /// <summary>TextureLoader.method649: packed RGB companion low 12 bits scale source RGB.</summary>
    public static HdrImage ToHdr(byte[] data, byte[] companion, int alphaMode)
    {
        var (width, height, pixels) = ToArgb(data, alphaMode);
        var (companionWidth, companionHeight, samples) = CacheImageCodec.DecodeArgb(companion);
        if (companionWidth != width || companionHeight != height)
            throw new NotSupportedException("HDR companion dimensions do not match the texture.");

        var values = new float[checked(width * height * 4)];
        for (var i = 0; i < pixels.Length; i++)
        {
            var pixel = pixels[i];
            var sample = samples[i];
            var g = (sample >> 8) & 0xFF;
            var b = sample & 0xFF;
            var multiplier = 1 + (((g << 8) | b) & 0xFFF) * 31f / 4096;
            var offset = i * 4;
            values[offset] = ((pixel >> 16) & 0xFF) / 255f * multiplier;
            values[offset + 1] = ((pixel >> 8) & 0xFF) / 255f * multiplier;
            values[offset + 2] = (pixel & 0xFF) / 255f * multiplier;
            values[offset + 3] = (pixel >>> 24) / 255f;
        }

        return new HdrImage(width, height, values);
    }

    /// <summary>Decodes a texture with its alpha mode applied into ARGB pixels, row by row from the top.</summary>
    public static (int Width, int Height, int[] Argb) ToArgb(byte[] data, int alphaMode)
    {
        var (width, height, pixels) = CacheImageCodec.DecodeArgb(data);
        ApplyAlpha(pixels, alphaMode);
        return (width, height, pixels);
    }

    /// <summary>Converts a cache image to PNG, retaining the material's decoded alpha.</summary>
    public static byte[] ToPng(byte[] data, int alphaMode)
    {
        var (width, height, pixels) = ToArgb(data, alphaMode);
        return CacheImageCodec.EncodeArgbPng(pixels, width, height);
    }

    private static void ApplyAlpha(int[] pixels, int alphaMode)
    {
        if (alphaMode == 0)
        {
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] |= unchecked((int)0xFF000000);
            }
        }
        else if (alphaMode == 1)
        {
            for (var i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                pixels[i] = (pixel & 0x00FFFFFF) == 0 ? 0 : pixel | unchecked((int)0xFF000000);
            }
        }
    }
}
