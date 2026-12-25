using Hagalaz.Services.Cache.Features.Rendering;
using SkiaSharp;

namespace Hagalaz.Services.Cache.Tests.Features.Rendering;

[TestClass]
public sealed class CacheImageCodecTests
{
    [TestMethod]
    public void DecodeArgb_PreservesTransparentRgbAndPartialAlphaUnpremultiplied()
    {
        var transparentWithRgb = TestImageFactory.Argb(255, 128, 64, 0);
        var partialAlpha = TestImageFactory.Argb(200, 100, 50, 128);
        var png = TestImageFactory.Png(2, 1, [transparentWithRgb, partialAlpha]);

        var (width, height, pixels) = CacheImageCodec.DecodeArgb(png);

        Assert.AreEqual((2, 1), (width, height));
        Assert.AreEqual(transparentWithRgb, pixels[0]);
        Assert.AreEqual(partialAlpha, pixels[1]);
    }

    [TestMethod]
    public void DecodeArgb_SupportsJpegBmpWebpGrayscaleAndIndexedPng()
    {
        var jpeg = TestImageFactory.Encoded(2, 2, SKEncodedImageFormat.Jpeg, new SKColor(255, 0, 0, 255));
        var bmp = TestImageFactory.Bmp24(2, 2, 10, 20, 30);
        var webp = TestImageFactory.Encoded(2, 2, SKEncodedImageFormat.Webp, new SKColor(40, 50, 60, 128));
        var gray = TestImageFactory.GrayscalePng(2, 2, 128);
        var indexed = TestImageFactory.IndexedPng(2, 1, [(255, 0, 0), (0, 255, 0)], [0, 1]);

        Assert.AreEqual((2, 2), DimensionTuple(CacheImageCodec.DecodeArgb(jpeg)));
        Assert.AreEqual(TestImageFactory.Argb(10, 20, 30, 255), CacheImageCodec.DecodeArgb(bmp).Argb[0]);
        Assert.AreEqual((2, 2), DimensionTuple(CacheImageCodec.DecodeArgb(webp)));
        Assert.AreEqual(TestImageFactory.Argb(128, 128, 128, 255), CacheImageCodec.DecodeArgb(gray).Argb[0]);
        var indexedDecoded = CacheImageCodec.DecodeArgb(indexed).Argb;
        Assert.AreEqual(TestImageFactory.Argb(255, 0, 0, 255), indexedDecoded[0]);
        Assert.AreEqual(TestImageFactory.Argb(0, 255, 0, 255), indexedDecoded[1]);
    }

    [TestMethod]
    public void DecodeSpriteFrames_AnimatedGif_CompositesDisposalModesOffsetsAndTransparency()
    {
        var palette = new (byte R, byte G, byte B)[]
        {
            (0, 0, 0),     // 0: transparent
            (255, 0, 0),   // 1: red
            (0, 255, 0),   // 2: green
            (0, 0, 255)    // 3: blue
        };
        var gif = TestImageFactory.AnimatedGif(
            2,
            1,
            palette,
            // Frame 0 (Keep): [red, green]
            (0, 0, 2, 1, Disposal: 1, TransparentIndex: 0, [1, 2]),
            // Frame 1 (RestorePrevious): sub-rect at (1,0) = [blue] -> [red, blue], then restores frame 0 ([red, green])
            (1, 0, 1, 1, Disposal: 3, TransparentIndex: 0, [3]),
            // Frame 2 (RestoreBackgroundColor): sub-rect at (0,0) = [blue] -> [blue, green], then clears (0,0) to transparent
            (0, 0, 1, 1, Disposal: 2, TransparentIndex: 0, [3]),
            // Frame 3 (Keep): sub-rect at (0,0) = [transparent] -> [transparent, green]
            (0, 0, 1, 1, Disposal: 1, TransparentIndex: 0, [0]));

        var (width, height, frames) = CacheImageCodec.DecodeSpriteFrames(gif);

        Assert.AreEqual((2, 1), (width, height));
        Assert.HasCount(4, frames);
        Assert.AreEqual(TestImageFactory.Argb(255, 0, 0), frames[0][0, 0]);
        Assert.AreEqual(TestImageFactory.Argb(0, 255, 0), frames[0][1, 0]);
        Assert.AreEqual(TestImageFactory.Argb(255, 0, 0), frames[1][0, 0]);
        Assert.AreEqual(TestImageFactory.Argb(0, 0, 255), frames[1][1, 0]);
        Assert.AreEqual(TestImageFactory.Argb(0, 0, 255), frames[2][0, 0]);
        Assert.AreEqual(TestImageFactory.Argb(0, 255, 0), frames[2][1, 0]);
        Assert.AreEqual(0, frames[3][0, 0] >>> 24);
        Assert.AreEqual(TestImageFactory.Argb(0, 255, 0), frames[3][1, 0]);
    }

    [TestMethod]
    public void DecodeSpriteFrames_AnimatedWebp_PreservesFramesAndAlpha()
    {
        var frame0 = new byte[] { 255, 0, 0, 128, 0, 255, 0, 255 };
        var frame1 = new byte[] { 0, 0, 255, 255, 10, 20, 30, 0 };
        var webp = TestImageFactory.MinimalAnimatedWebp(2, 1, frame0, frame1);

        var (width, height, frames) = CacheImageCodec.DecodeSpriteFrames(webp);

        Assert.AreEqual((2, 1), (width, height));
        Assert.HasCount(2, frames);
        Assert.AreEqual(TestImageFactory.Argb(255, 0, 0, 128), frames[0][0, 0]);
        Assert.AreEqual(TestImageFactory.Argb(0, 255, 0, 255), frames[0][1, 0]);
        Assert.AreEqual(TestImageFactory.Argb(0, 0, 255, 255), frames[1][0, 0]);
        Assert.AreEqual(0, frames[1][1, 0] >>> 24);
    }

    [TestMethod]
    public void DecodeSpriteFrames_AnimatedWebp_BlendsSubRectangleOverPriorFrame()
    {
        var frame0 = new byte[]
        {
            255, 0, 0, 255,
            255, 0, 0, 255,
            0, 255, 0, 255,
            0, 255, 0, 255
        };
        var frame1SubRect = new byte[]
        {
            0, 0, 255, 128,
            0, 0, 0, 0
        };
        var webp = TestImageFactory.AnimatedWebp(
            4,
            1,
            (0, 0, 4, 1, Blend: false, frame0),
            (2, 0, 2, 1, Blend: true, frame1SubRect));

        var (width, height, frames) = CacheImageCodec.DecodeSpriteFrames(webp);

        Assert.AreEqual((4, 1), (width, height));
        Assert.HasCount(2, frames);
        Assert.AreEqual(TestImageFactory.Argb(255, 0, 0, 255), frames[1][0, 0]);
        Assert.AreEqual(TestImageFactory.Argb(255, 0, 0, 255), frames[1][1, 0]);
        var blended = frames[1][2, 0];
        Assert.AreEqual(255, blended >>> 24);
        Assert.AreEqual(0, (blended >> 16) & 0xFF);
        Assert.IsTrue(((blended >> 8) & 0xFF) is 127 or 128, $"Expected blended green ~127-128, got {(blended >> 8) & 0xFF}.");
        Assert.IsTrue((blended & 0xFF) is 127 or 128, $"Expected blended blue ~127-128, got {blended & 0xFF}.");
        Assert.AreEqual(TestImageFactory.Argb(0, 255, 0, 255), frames[1][3, 0]);
    }

    [TestMethod]
    public void Decode_RejectsEmptyCorruptTruncatedAndOversizedInputs()
    {
        Assert.Throws<InvalidDataException>(() => CacheImageCodec.DecodeArgb([]));
        Assert.Throws<InvalidDataException>(() => CacheImageCodec.DecodeArgb("not an image"u8));

        var validPng = TestImageFactory.SolidPng(8, 8, TestImageFactory.Argb(100, 120, 140));
        var truncatedPng = validPng[..(validPng.Length / 2)];
        Assert.Throws<InvalidDataException>(() => CacheImageCodec.DecodeArgb(truncatedPng));
        Assert.Throws<InvalidDataException>(() => CacheImageCodec.DecodeSpriteFrames(truncatedPng));

        var oversizedWidth = TestImageFactory.Rgb24Png(ushort.MaxValue + 1, 1, new (byte, byte, byte)[ushort.MaxValue + 1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => CacheImageCodec.DecodeSpriteFrames(oversizedWidth));

        var exceedsBudget = TestImageFactory.BmpHeaderWithDimensions(5000, 5000);
        Assert.Throws<ArgumentOutOfRangeException>(() => CacheImageCodec.DecodeSpriteFrames(exceedsBudget));
        Assert.Throws<InvalidDataException>(() => CacheImageCodec.DecodeArgb(exceedsBudget));
    }

    private static (int Width, int Height) DimensionTuple((int Width, int Height, int[] Argb) decoded) =>
        (decoded.Width, decoded.Height);
}
