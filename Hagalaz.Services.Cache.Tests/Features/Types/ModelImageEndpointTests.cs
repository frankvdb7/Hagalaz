using System.Net;
using Hagalaz.Cache.Logic.Codecs;
using Hagalaz.Cache.Models;
using Hagalaz.Services.Cache.Features.Models;
using Hagalaz.Services.Cache.Features.Rendering;
using Hagalaz.TestSupport;

namespace Hagalaz.Services.Cache.Tests.Features.Types;

[TestClass]
public sealed class ModelImageEndpointTests
{
    private static readonly byte[] TriangleModel = [0, 0, 1, 3, 1, 64, 65, 65, 0, 43, 1, 0, 127, 74, 54, 84, 0, 0, 0, 1, 0, 2,
        0, 3, 0, 1, 1, 0, 0, 0, 0, 1, 0, 0, 2, 0, 1, 0, 0, 0, 3, 0, 1, 255, 255];

    [TestMethod]
    public async Task WidgetImage_AppliesTheComponentCameraOffset()
    {
        await using var app = await StartAsync();
        using var client = CacheServiceTestHost.CreateClient(app);
        const string path = "/api/v1/cache/models/0/widget-image?width=64&height=48&zoom=300&pitch=0&yaw=1024&roll=0&y=0&z=0&flags=1&baseWidth=0&baseHeight=0";

        var centered = CacheImageCodec.DecodeArgb(await client.GetByteArrayAsync(path + "&x=0"));
        var shifted = CacheImageCodec.DecodeArgb(await client.GetByteArrayAsync(path + "&x=8"));
        Assert.AreEqual((64, 48), (centered.Width, centered.Height));
        Assert.AreEqual(FirstDrawnColumn(centered) + 8, FirstDrawnColumn(shifted));
    }

    private static int FirstDrawnColumn((int Width, int Height, int[] Argb) image) =>
        Enumerable.Range(0, image.Width).First(x => Enumerable.Range(0, image.Height).Any(y => (image.Argb[y * image.Width + x] >>> 24) > 0));

    [TestMethod]
    public async Task Image_RendersAnyModelAtTheRequestedSizeAndRevalidates()
    {
        await using var app = await StartAsync();
        using var client = CacheServiceTestHost.CreateClient(app);

        using var response = await client.GetAsync("/api/v1/cache/models/0/image?width=64&height=48");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync());
        Assert.AreEqual("image/png", response.Content.Headers.ContentType?.MediaType);
        var (width, height, _) = CacheImageCodec.DecodeArgb(await response.Content.ReadAsByteArrayAsync());
        Assert.AreEqual((64, 48), (width, height));

        using var conditional = new HttpRequestMessage(HttpMethod.Get, "/api/v1/cache/models/0/image?width=64&height=48");
        conditional.Headers.IfNoneMatch.Add(response.Headers.ETag!);
        using var notModified = await client.SendAsync(conditional);
        Assert.AreEqual(HttpStatusCode.NotModified, notModified.StatusCode);

        using var other = await client.GetAsync("/api/v1/cache/models/0/image");
        Assert.AreNotEqual(response.Headers.ETag, other.Headers.ETag);
    }

    [TestMethod]
    [DataRow("/api/v1/cache/models/-1/image", HttpStatusCode.BadRequest)]
    [DataRow("/api/v1/cache/models/0/image?width=7", HttpStatusCode.BadRequest)]
    [DataRow("/api/v1/cache/models/0/image?height=513", HttpStatusCode.BadRequest)]
    [DataRow("/api/v1/cache/models/9/image", HttpStatusCode.NotFound)]
    public async Task Image_RejectsInvalidRequestsAndMissingModels(string url, HttpStatusCode expected)
    {
        await using var app = await StartAsync();
        using var client = CacheServiceTestHost.CreateClient(app);
        using var response = await client.GetAsync(url);
        Assert.AreEqual(expected, response.StatusCode);
    }

    private static async Task<Microsoft.AspNetCore.Builder.WebApplication> StartAsync()
    {
        var store = new MemoryFileStore();
        var table = new ReferenceTable(7, 1, 0, 1);
        var entry = new ReferenceTableEntry(0);
        entry.InitializeEntries(1);
        entry.AddEntry(0, new ReferenceTableChildEntry(0));
        table.AddEntry(0, entry);
        using var encoded = new ReferenceTableCodec().Encode(table);
        store.Set(255, 7, ContainerBytes(encoded.ToArray()));
        store.Set(7, 0, ContainerBytes(TriangleModel));
        return await CacheServiceTestHost.StartAsync(store, group => group.MapModelEndpoints());
    }

    private static byte[] ContainerBytes(byte[] bytes)
    {
        using var container = new Container(new MemoryStream(bytes));
        return container.Encode();
    }
}
