using System.Net;
using System.Net.Http.Json;
using Hagalaz.Cache.Logic.Codecs;
using Hagalaz.Cache.Models;
using Hagalaz.Services.Cache.Features.Rendering;
using Hagalaz.Services.Cache.Features.Types;
using Hagalaz.Services.Cache.Features.Types.Dtos;
using Hagalaz.Services.Cache.Tests.Features.Rendering;
using Hagalaz.TestSupport;

namespace Hagalaz.Services.Cache.Tests.Features;

[TestClass]
public sealed class SpriteImageMutationTests
{
    [TestMethod]
    public async Task ReplaceSpriteImage_PngPersistsAndCanBeRead()
    {
        var color = TestImageFactory.Argb(240, 20, 40, 255);
        await AssertReplacementRoundTripsAsync(TestImageFactory.SolidPng(2, 1, color), [color]);
    }

    [TestMethod]
    public async Task ReplaceSpriteImage_AnimatedGifPreservesEveryFrame()
    {
        var first = TestImageFactory.Argb(255, 0, 0, 255);
        var second = TestImageFactory.Argb(0, 0, 255, 255);
        var gif = TestImageFactory.AnimatedGif(
            2,
            1,
            [(0, 0, 0), (255, 0, 0), (0, 0, 255)],
            (0, 0, 2, 1, 2, null, [1, 1]),
            (0, 0, 2, 1, 2, null, [2, 2]));

        await AssertReplacementRoundTripsAsync(gif, [first, second]);
    }

    [TestMethod]
    public async Task ReplaceSpriteImage_AnimatedWebpPreservesEveryFrame()
    {
        var first = TestImageFactory.Argb(255, 0, 0, 128);
        var second = TestImageFactory.Argb(0, 0, 255, 255);
        var webp = TestImageFactory.MinimalAnimatedWebp(
            2,
            1,
            [255, 0, 0, 128, 255, 0, 0, 128],
            [0, 0, 255, 255, 0, 0, 255, 255]);

        await AssertReplacementRoundTripsAsync(webp, [first, second]);
    }

    [TestMethod]
    public async Task ReplaceSpriteImage_WithTooManyColorsReturnsBadRequest()
    {
        await AssertRejectedWithoutMutationAsync(CreateHighColorPng(), HttpStatusCode.BadRequest, "256 palette entries");
    }

    [TestMethod]
    public async Task ReplaceSpriteImage_WidthAboveFormatLimitReturnsBadRequestWithoutWriting()
    {
        await AssertRejectedWithoutMutationAsync(
            TestImageFactory.Rgb24Png(ushort.MaxValue + 1, 1, new (byte, byte, byte)[ushort.MaxValue + 1]),
            HttpStatusCode.BadRequest,
            "65535");
    }

    [TestMethod]
    public async Task ReplaceSpriteImage_ExceedingPixelBudgetReturnsBadRequestWithoutWriting()
    {
        await AssertRejectedWithoutMutationAsync(TestImageFactory.BmpHeaderWithDimensions(5000, 5000), HttpStatusCode.BadRequest, "pixel budget");
    }

    [TestMethod]
    public async Task ReplaceSpriteImage_InvalidOrTruncatedPayloadReturnsUnprocessableWithoutWriting()
    {
        await AssertRejectedWithoutMutationAsync("not an image"u8.ToArray(), HttpStatusCode.UnprocessableEntity, "Unsupported");
        var validPng = TestImageFactory.SolidPng(8, 8, TestImageFactory.Argb(20, 40, 60));
        await AssertRejectedWithoutMutationAsync(validPng[..(validPng.Length / 2)], HttpStatusCode.UnprocessableEntity, "Unsupported cache data");
    }

    private static async Task AssertRejectedWithoutMutationAsync(byte[] payload, HttpStatusCode expectedStatus, string expectedText)
    {
        var store = CreateStore();
        var initialArchive = store.GetBytes(8, 0);
        var initialReferenceTable = store.GetBytes(255, 8);

        await using var app = await CacheServiceTestHost.StartAsync(store, cacheGroup => cacheGroup.MapTypeEndpoints());
        using var client = CacheServiceTestHost.CreateClient(app);
        using var content = new ByteArrayContent(payload);

        using var response = await client.PostAsync("/api/v1/cache/types/sprites/0/image", content);

        var responseBody = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(expectedStatus, response.StatusCode, responseBody);
        StringAssert.Contains(responseBody, expectedText);
        CollectionAssert.AreEqual(initialArchive, store.GetBytes(8, 0), "A rejected upload must not alter the existing archive.");
        CollectionAssert.AreEqual(initialReferenceTable, store.GetBytes(255, 8), "A rejected upload must not alter the reference table.");
    }

    private static async Task AssertReplacementRoundTripsAsync(byte[] sourceBytes, int[] expectedFrameColors)
    {
        const int spriteId = 0;
        var store = CreateStore();

        await using var app = await CacheServiceTestHost.StartAsync(store, cacheGroup => cacheGroup.MapTypeEndpoints());
        using var client = CacheServiceTestHost.CreateClient(app);

        using var content = new ByteArrayContent(sourceBytes);
        using var mutationResponse = await client.PostAsync($"/api/v1/cache/types/sprites/{spriteId}/image", content);
        Assert.AreEqual(HttpStatusCode.OK, mutationResponse.StatusCode, await mutationResponse.Content.ReadAsStringAsync());

        var mutation = await mutationResponse.Content.ReadFromJsonAsync<ReplaceSpriteImageResultDto>();
        Assert.IsNotNull(mutation);
        Assert.AreEqual(2, mutation.Width);
        Assert.AreEqual(1, mutation.Height);
        Assert.AreEqual(expectedFrameColors.Length, mutation.FrameCount);

        var sprite = await client.GetFromJsonAsync<GetSpriteDefinitionDto>($"/api/v1/cache/types/sprites/{spriteId}");
        Assert.IsNotNull(sprite);
        Assert.AreEqual(2, sprite.Width);
        Assert.AreEqual(1, sprite.Height);
        Assert.AreEqual(expectedFrameColors.Length, sprite.FrameCount);

        for (var frameIndex = 0; frameIndex < expectedFrameColors.Length; frameIndex++)
        {
            using var imageResponse = await client.GetAsync($"/api/v1/cache/types/sprites/{spriteId}/image?frame={frameIndex}");
            Assert.AreEqual(HttpStatusCode.OK, imageResponse.StatusCode, await imageResponse.Content.ReadAsStringAsync());

            var imageBytes = await imageResponse.Content.ReadAsByteArrayAsync();
            var (width, height, pixels) = CacheImageCodec.DecodeArgb(imageBytes);
            Assert.AreEqual(2, width);
            Assert.AreEqual(1, height);
            Assert.AreEqual(expectedFrameColors[frameIndex], pixels[0]);
            Assert.AreEqual(expectedFrameColors[frameIndex], pixels[1]);
        }
    }

    private static MemoryFileStore CreateStore()
    {
        var store = new MemoryFileStore();
        var referenceTableCodec = new ReferenceTableCodec();
        var table = new ReferenceTable(7, 1, 0, 1);
        var archiveEntry = new ReferenceTableEntry(0);
        archiveEntry.InitializeEntries(1);
        archiveEntry.AddEntry(0, new ReferenceTableChildEntry(0));
        table.AddEntry(0, archiveEntry);

        using (var encodedTable = referenceTableCodec.Encode(table))
        {
            store.Set(255, 8, EncodeContainer(encodedTable.ToArray()));
        }

        store.Set(8, 0, EncodeContainer([0]));
        return store;
    }

    private static byte[] CreateHighColorPng()
    {
        var pixels = new int[257];
        for (var x = 0; x < pixels.Length; x++)
        {
            pixels[x] = TestImageFactory.Argb((byte)x, (byte)(x >> 8), 0, 255);
        }

        return TestImageFactory.Png(257, 1, pixels);
    }

    private static byte[] EncodeContainer(byte[] data)
    {
        using var container = new Container(new MemoryStream(data));
        return container.Encode();
    }
}
