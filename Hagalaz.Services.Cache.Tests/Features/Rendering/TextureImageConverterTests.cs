using Hagalaz.Services.Cache.Features.Rendering;

namespace Hagalaz.Services.Cache.Tests.Features.Rendering;

[TestClass]
public sealed class TextureImageConverterTests
{
    [TestMethod]
    public void ToHdr_UsesPackedLowTwelveBitsAndPreservesAlphaAndRowOrder()
    {
        var sourceBytes = TestImageFactory.Png(1, 2,
        [
            TestImageFactory.Argb(255, 128, 64, 96),
            TestImageFactory.Argb(0, 0, 0, 255)
        ]);
        var hdrBytes = TestImageFactory.Png(1, 2,
        [
            TestImageFactory.Argb(233, 248, 0, 255), // 0x800, not red or upper green bits.
            TestImageFactory.Argb(255, 255, 255, 255)
        ]);

        var result = TextureImageConverter.ToHdr(sourceBytes, hdrBytes, 2);

        Assert.AreEqual(1, result.Width);
        Assert.AreEqual(2, result.Height);
        Assert.AreEqual(16.5f, result.Rgba[0]);
        Assert.AreEqual(128 / 255f * 16.5f, result.Rgba[1]);
        Assert.AreEqual(64 / 255f * 16.5f, result.Rgba[2]);
        Assert.AreEqual(96 / 255f, result.Rgba[3]);
        CollectionAssert.AreEqual(new float[] { 0, 0, 0, 1 }, result.Rgba[4..]);
        Assert.AreEqual(0f, TextureImageConverter.ToHdr(sourceBytes, hdrBytes, 1).Rgba[7]);
    }

    [TestMethod]
    public void ToHdr_ExpandsGrayscaleCompanionBeforeTakingPackedLowBits()
    {
        var sourceBytes = TestImageFactory.SolidPng(1, 1, TestImageFactory.Argb(255, 255, 255, 10));
        var hdrBytes = TestImageFactory.GrayscalePng(1, 1, 128);

        var result = TextureImageConverter.ToHdr(sourceBytes, hdrBytes, 0);

        CollectionAssert.AreEqual(new[] { 1.96875f, 1.96875f, 1.96875f, 1f }, result.Rgba);
    }

    [TestMethod]
    public void ToHdr_RejectsMismatchedCompanionDimensions()
    {
        var sourceBytes = TestImageFactory.SolidPng(1, 1, 0);
        var hdrBytes = TestImageFactory.SolidPng(2, 1, 0);

        Assert.Throws<NotSupportedException>(() => TextureImageConverter.ToHdr(sourceBytes, hdrBytes, 0));
    }

    [TestMethod]
    public void ToPng_CutoutAlphaSurvivesRgbSourceMetadata()
    {
        var input = TestImageFactory.Rgb24Png(2, 1, [(0, 0, 0), (80, 92, 42)]);

        var (_, _, pixels) = CacheImageCodec.DecodeArgb(TextureImageConverter.ToPng(input, 1));

        Assert.AreEqual(0, pixels[0]);
        Assert.AreEqual(TestImageFactory.Argb(80, 92, 42, 255), pixels[1]);
    }

    [TestMethod]
    [DataRow(0, 255)]
    [DataRow(2, 96)]
    public void ToPng_RespectsOpaqueAndBlendedModes(int mode, int expectedAlpha)
    {
        var input = TestImageFactory.SolidPng(1, 1, TestImageFactory.Argb(12, 34, 56, 96));

        var (_, _, pixels) = CacheImageCodec.DecodeArgb(TextureImageConverter.ToPng(input, mode));

        Assert.AreEqual(TestImageFactory.Argb(12, 34, 56, (byte)expectedAlpha), pixels[0]);
    }
}
