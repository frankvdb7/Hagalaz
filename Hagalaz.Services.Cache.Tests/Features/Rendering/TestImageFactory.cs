using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Services.Cache.Features.Rendering;
using SkiaSharp;

namespace Hagalaz.Services.Cache.Tests.Features.Rendering;

internal static class TestImageFactory
{
    public static int Argb(byte r, byte g, byte b, byte a = 255) => SpriteFrame.PackArgb(r, g, b, a);

    public static byte[] Png(int width, int height, int[] pixels) =>
        CacheImageCodec.EncodeArgbPng(pixels, width, height);

    public static byte[] SolidPng(int width, int height, int argb)
    {
        var pixels = new int[width * height];
        Array.Fill(pixels, argb);
        return Png(width, height, pixels);
    }

    public static byte[] Encoded(int width, int height, SKEncodedImageFormat format, SKColor color, int quality = 100)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, color.Alpha == 255 ? SKAlphaType.Opaque : SKAlphaType.Unpremul));
        bitmap.Erase(color);
        using var pixmap = bitmap.PeekPixels() ?? throw new InvalidOperationException("Failed to peek pixels.");
        using var encoded = pixmap.Encode(format, quality) ?? throw new InvalidOperationException($"Failed to encode {format}.");
        return encoded.ToArray();
    }

    public static byte[] GrayscalePng(int width, int height, byte level)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Gray8, SKAlphaType.Opaque));
        bitmap.GetPixelSpan().Fill(level);
        using var pixmap = bitmap.PeekPixels() ?? throw new InvalidOperationException("Failed to peek pixels.");
        using var encoded = pixmap.Encode(SKEncodedImageFormat.Png, 100) ?? throw new InvalidOperationException("Failed to encode grayscale PNG.");
        return encoded.ToArray();
    }

    public static byte[] Rgb24Png(int width, int height, (byte R, byte G, byte B)[] pixels)
    {
        var rawScanlines = new byte[height * (1 + width * 3)];
        for (var y = 0; y < height; y++)
        {
            var rowStart = y * (1 + width * 3);
            for (var x = 0; x < width; x++)
            {
                var p = pixels[y * width + x];
                var offset = rowStart + 1 + x * 3;
                rawScanlines[offset] = p.R;
                rawScanlines[offset + 1] = p.G;
                rawScanlines[offset + 2] = p.B;
            }
        }

        return CreatePngWithChunks(width, height, colorType: 2, plte: null, rawScanlines);
    }

    public static byte[] IndexedPng(int width, int height, (byte R, byte G, byte B)[] palette, byte[] indices)
    {
        var plte = new byte[palette.Length * 3];
        for (var i = 0; i < palette.Length; i++)
        {
            plte[i * 3] = palette[i].R;
            plte[i * 3 + 1] = palette[i].G;
            plte[i * 3 + 2] = palette[i].B;
        }

        var raw = new byte[height * (1 + width)];
        for (var y = 0; y < height; y++)
        {
            indices.AsSpan(y * width, width).CopyTo(raw.AsSpan(y * (1 + width) + 1, width));
        }

        return CreatePngWithChunks(width, height, colorType: 3, plte, raw);
    }

    public static byte[] Bmp24(int width, int height, byte r, byte g, byte b)
    {
        var stride = ((width * 3) + 3) & ~3;
        var pixelBytes = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = y * stride + x * 3;
                pixelBytes[offset] = b;
                pixelBytes[offset + 1] = g;
                pixelBytes[offset + 2] = r;
            }
        }

        return CreateBmp24(width, height, pixelBytes);
    }

    public static byte[] BmpHeaderWithDimensions(int width, int height) =>
        CreateBmp24(width, height, [0, 0, 0, 0]);

    private static byte[] CreateBmp24(int width, int height, byte[] pixelBytes)
    {
        var fileSize = 54 + pixelBytes.Length;
        var bmp = new byte[fileSize];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(2, 4), fileSize);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(10, 4), 54); // pixel offset
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(14, 4), 40); // DIB header size
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(18, 4), width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(22, 4), height);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bmp.AsSpan(26, 2), 1); // planes
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bmp.AsSpan(28, 2), 24); // bpp
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(34, 4), pixelBytes.Length);
        pixelBytes.CopyTo(bmp, 54);
        return bmp;
    }

    private static byte[] CreatePngWithChunks(int width, int height, byte colorType, byte[]? plte, byte[]? rawScanlines)
    {
        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var ihdr = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8;
        ihdr[9] = colorType;
        WritePngChunk(output, "IHDR"u8, ihdr);

        if (plte is not null)
        {
            WritePngChunk(output, "PLTE"u8, plte);
        }

        if (rawScanlines is not null)
        {
            using var compressed = new MemoryStream();
            using (var zlib = new System.IO.Compression.ZLibStream(compressed, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
            {
                zlib.Write(rawScanlines);
            }

            WritePngChunk(output, "IDAT"u8, compressed.ToArray());
        }

        WritePngChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    public static byte[] AnimatedGif(
        int width,
        int height,
        (byte R, byte G, byte B)[] palette,
        params (int X, int Y, int W, int H, byte Disposal, byte? TransparentIndex, byte[] Indices)[] frames)
    {
        // Minimal valid GIF89a writer using uncompressed LZW code blocks so tests control disposal, offsets, and transparency exactly.
        using var output = new MemoryStream();
        output.Write("GIF89a"u8);
        WriteU16LE(output, (ushort)width);
        WriteU16LE(output, (ushort)height);
        output.WriteByte(0x80 | 0x01); // global color table flag + 4 colors (2^(1+1))
        output.WriteByte(0); // bg color index
        output.WriteByte(0); // pixel aspect ratio

        for (var i = 0; i < 4; i++)
        {
            var c = i < palette.Length ? palette[i] : ((byte)0, (byte)0, (byte)0);
            output.WriteByte(c.Item1);
            output.WriteByte(c.Item2);
            output.WriteByte(c.Item3);
        }

        // Netscape loop extension
        output.Write([0x21, 0xFF, 0x0B]);
        output.Write("NETSCAPE2.0"u8);
        output.Write([0x03, 0x01, 0x00, 0x00, 0x00]);

        foreach (var frame in frames)
        {
            // Graphic Control Extension
            output.Write([0x21, 0xF9, 0x04]);
            var packed = (byte)(((frame.Disposal & 0x07) << 2) | (frame.TransparentIndex.HasValue ? 1 : 0));
            output.WriteByte(packed);
            WriteU16LE(output, 10); // 100ms delay
            output.WriteByte(frame.TransparentIndex ?? 0);
            output.WriteByte(0);

            // Image Descriptor
            output.WriteByte(0x2C);
            WriteU16LE(output, (ushort)frame.X);
            WriteU16LE(output, (ushort)frame.Y);
            WriteU16LE(output, (ushort)frame.W);
            WriteU16LE(output, (ushort)frame.H);
            output.WriteByte(0); // no local color table

            // Uncompressed LZW with minCodeSize = 2 (clear=4, eoi=5, literals 0..3)
            output.WriteByte(2);
            var lzw = EncodeUncompressedLzw(frame.Indices);
            var offset = 0;
            while (offset < lzw.Length)
            {
                var chunk = Math.Min(255, lzw.Length - offset);
                output.WriteByte((byte)chunk);
                output.Write(lzw, offset, chunk);
                offset += chunk;
            }
            output.WriteByte(0); // block terminator
        }

        output.WriteByte(0x3B); // trailer
        return output.ToArray();
    }

    private static byte[] EncodeUncompressedLzw(byte[] indices)
    {
        // Emit 3-bit codes with periodic Clear codes (4) to stay strictly in 3-bit width.
        var bits = 0;
        var bitCount = 0;
        var result = new List<byte>();

        void WriteCode(int code)
        {
            bits |= code << bitCount;
            bitCount += 3;
            while (bitCount >= 8)
            {
                result.Add((byte)(bits & 0xFF));
                bits >>= 8;
                bitCount -= 8;
            }
        }

        WriteCode(4); // clear
        foreach (var index in indices)
        {
            WriteCode(index & 0x03);
            WriteCode(4); // keep table width fixed at 3 bits
        }
        WriteCode(5); // end of information
        if (bitCount > 0) result.Add((byte)(bits & 0xFF));
        return result.ToArray();
    }

    private static void WriteU16LE(Stream stream, ushort value)
    {
        stream.WriteByte((byte)(value & 0xFF));
        stream.WriteByte((byte)(value >> 8));
    }

    private static void WritePngChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        var len = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        stream.Write(len);
        stream.Write(type);
        stream.Write(data);

        var crcInput = new byte[4 + data.Length];
        type.CopyTo(crcInput);
        data.CopyTo(crcInput.AsSpan(4));
        var crc = ComputeCrc32(crcInput);
        var crcBytes = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        stream.Write(crcBytes);
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }

    public static byte[] MinimalAnimatedWebp(int width, int height, byte[] firstRgba, byte[] secondRgba) =>
        AnimatedWebp(
            width,
            height,
            (0, 0, width, height, Blend: false, firstRgba),
            (0, 0, width, height, Blend: false, secondRgba));

    public static byte[] AnimatedWebp(
        int width,
        int height,
        params (int X, int Y, int W, int H, bool Blend, byte[] Rgba)[] frames)
    {
        using var data = new MemoryStream();
        byte[] MakeSingleWebpChunkPayload(int frameWidth, int frameHeight, byte[] rgba)
        {
            using var bitmap = new SKBitmap(new SKImageInfo(frameWidth, frameHeight, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            rgba.CopyTo(bitmap.GetPixelSpan());
            using var pixmap = bitmap.PeekPixels() ?? throw new InvalidOperationException();
            using var encoded = pixmap.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossless, 100)) ?? throw new InvalidOperationException();
            var bytes = encoded.ToArray();
            // Strip RIFF header (12 bytes) to get VP8/VP8L/ALPH chunks
            return bytes[12..];
        }

        byte[] BuildAnmf(int x, int y, int frameWidth, int frameHeight, bool blend, byte[] payload)
        {
            if ((x & 1) != 0 || (y & 1) != 0)
            {
                throw new ArgumentException("WebP ANMF frame offsets must be even.");
            }

            var buf = new byte[16 + payload.Length];
            // X/2, Y/2, W-1, H-1 (all 24-bit LE)
            var xHalf = x >> 1;
            var yHalf = y >> 1;
            var wm1 = frameWidth - 1;
            var hm1 = frameHeight - 1;
            buf[0] = (byte)xHalf; buf[1] = (byte)(xHalf >> 8); buf[2] = (byte)(xHalf >> 16);
            buf[3] = (byte)yHalf; buf[4] = (byte)(yHalf >> 8); buf[5] = (byte)(yHalf >> 16);
            buf[6] = (byte)wm1; buf[7] = (byte)(wm1 >> 8); buf[8] = (byte)(wm1 >> 16);
            buf[9] = (byte)hm1; buf[10] = (byte)(hm1 >> 8); buf[11] = (byte)(hm1 >> 16);
            buf[12] = 100; // duration ms
            buf[15] = (byte)(blend ? 0x00 : 0x02); // bit 1 = do not blend
            payload.CopyTo(buf, 16);
            return buf;
        }

        void WriteChunk(Stream s, string fourCc, byte[] payload)
        {
            s.Write(System.Text.Encoding.ASCII.GetBytes(fourCc));
            var len = new byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(len, payload.Length);
            s.Write(len);
            s.Write(payload);
            if ((payload.Length & 1) == 1) s.WriteByte(0);
        }

        using var riffBody = new MemoryStream();
        riffBody.Write("WEBP"u8);

        var vp8x = new byte[10];
        vp8x[0] = 0x12; // animation (0x02) + alpha (0x10)
        var cw = width - 1;
        var ch = height - 1;
        vp8x[4] = (byte)cw; vp8x[5] = (byte)(cw >> 8); vp8x[6] = (byte)(cw >> 16);
        vp8x[7] = (byte)ch; vp8x[8] = (byte)(ch >> 8); vp8x[9] = (byte)(ch >> 16);
        WriteChunk(riffBody, "VP8X", vp8x);

        var anim = new byte[6]; // bg = 0, loop = 0
        WriteChunk(riffBody, "ANIM", anim);
        foreach (var frame in frames)
        {
            var payload = MakeSingleWebpChunkPayload(frame.W, frame.H, frame.Rgba);
            WriteChunk(riffBody, "ANMF", BuildAnmf(frame.X, frame.Y, frame.W, frame.H, frame.Blend, payload));
        }

        var body = riffBody.ToArray();
        data.Write("RIFF"u8);
        var totalSize = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(totalSize, body.Length);
        data.Write(totalSize);
        data.Write(body);
        return data.ToArray();
    }
}
