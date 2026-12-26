using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Services.Cache.Features.Rendering;
using Hagalaz.TestSupport;

namespace Hagalaz.Services.Cache.Tests.Features.Rendering;

[TestClass]
public sealed class TextureSourceTests
{
    private static byte[] MaterialTable()
    {
        var data = new byte[2 + 3 + 2 * 23];
        data[0] = 0; data[1] = 3;
        data[2] = 1; data[3] = 0; data[4] = 1;
        data[^2] = 0; data[^1] = 1;
        return data;
    }

    private static TextureSource Source(RenderingTestCache cache) => new(
        cache.Get<ICacheAPI>(),
        cache.Get<ITypeCodec<IMaterialTableType>>(),
        cache.Get<ISpriteTypeCodec>());

    private static RenderingTestCache CreateCache() => new(services => services.AddCacheRendering());

    [TestMethod]
    public void Material_ReadsTheTableOncePerInstance()
    {
        using var cache = CreateCache().Archive(TextureSource.MaterialIndex, 0, (0, MaterialTable()));
        var source = Source(cache);

        Assert.AreEqual(0, source.Material(0).AlphaMode);
        Assert.AreEqual(1, source.Material(2).AlphaMode);
        Assert.AreEqual(1, cache.Store.GetReadCount(TextureSource.MaterialIndex, 0));
    }

    [TestMethod]
    public void Material_RejectsATextureWithoutMaterial()
    {
        using var cache = CreateCache().Archive(TextureSource.MaterialIndex, 0, (0, MaterialTable()));

        var error = Assert.Throws<NotSupportedException>(() => Source(cache).Material(1));
        Assert.AreEqual("The texture has no material definition.", error.Message);
    }

    [TestMethod]
    public void For_LeavesOutMissingTextures()
    {
        using var cache = CreateCache().Archive(TextureSource.MaterialIndex, 0, (0, MaterialTable()));

        Assert.IsEmpty(Source(cache).For([0, 1, -1]));
    }

    [TestMethod]
    public void Font_RequiresTheQuantityFont()
    {
        using var cache = CreateCache();

        var error = Assert.Throws<NotSupportedException>(() => Source(cache).Font());
        Assert.AreEqual("The p11_full font is not available in the cache.", error.Message);
    }

    [TestMethod]
    public void Font_LoadsTheQuantityFontOnce()
    {
        using var cache = CreateCache().Font();
        var source = Source(cache);

        Assert.AreSame(source.Font(), source.Font());
        Assert.AreEqual(1, cache.Store.GetReadCount(TextureSource.SpriteIndex, 0));
    }
}
