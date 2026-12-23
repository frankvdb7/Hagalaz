using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Logic.Codecs;

using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Abstractions.Types.Factories;
using Hagalaz.Cache.Models;
using Hagalaz.Cache.Types.Providers;
using NSubstitute;
using Xunit;

namespace Hagalaz.Cache.Tests;

public sealed class NpcTypeProviderSparseRangeTests
{
    [Fact]
    public void GetRange_UsesFactoryForMissingArchiveAndMatchesIndividualGets()
    {
        var table = CreateReferenceTableWithArchiveGap();
        Assert.NotNull(table.GetEntry(0));
        Assert.Null(table.GetEntry(1));
        Assert.NotNull(table.GetEntry(2));

        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(18).Returns(table);
        var firstArchive = CreateArchive();
        var lastArchive = CreateArchive();
        cache.ReadArchive(18, 0).Returns(firstArchive);
        cache.ReadArchive(18, 2).Returns(lastArchive);
        cache.Read(18, 0, 0).Returns(_ => new MemoryStream());
        cache.Read(18, 2, 0).Returns(_ => new MemoryStream());

        var firstType = Substitute.For<INpcType>();
        var lastType = Substitute.For<INpcType>();
        var codec = Substitute.For<INpcTypeCodec>();
        codec.Decode(0, Arg.Any<MemoryStream>()).Returns(firstType);
        codec.Decode(256, Arg.Any<MemoryStream>()).Returns(lastType);
        var fallbacks = new Dictionary<int, INpcType>();
        var factory = Substitute.For<ITypeFactory<INpcType>>();
        factory.CreateType(Arg.Any<int>()).Returns(callInfo =>
        {
            var typeId = callInfo.Arg<int>();
            if (!fallbacks.TryGetValue(typeId, out var fallback))
            {
                fallback = Substitute.For<INpcType>();
                fallbacks.Add(typeId, fallback);
            }

            return fallback;
        });
        var hook = Substitute.For<ITypeEventHook<INpcType>>();
        var provider = new NpcTypeProvider(cache, codec, factory, hook);

        var range = provider.GetRange(0, 257);

        Assert.Equal(257, range.Length);
        cache.Received(1).ReadArchive(18, 0);
        cache.DidNotReceive().ReadArchive(18, 1);
        cache.Received(1).ReadArchive(18, 2);
        hook.Received(1).AfterDecode(provider, Arg.Is<INpcType[]>(types => types != null && types.Length == 257));

        for (var typeId = 0; typeId < range.Length; typeId++)
        {
            Assert.Same(provider.Get(typeId), range[typeId]);
        }
    }

    private static ReferenceTable CreateReferenceTableWithArchiveGap()
    {
        var table = new ReferenceTable(7, 1, 0, 2);
        foreach (var archiveId in new[] { 0, 2 })
        {
            var entry = new ReferenceTableEntry(archiveId);
            entry.InitializeEntries(1);
            entry.AddEntry(0, new ReferenceTableChildEntry(0));
            table.AddEntry(archiveId, entry);
        }

        return table;
    }

    private static Archive CreateArchive()
    {
        var archive = new Archive(1);
        archive.Entries![0] = new MemoryStream();
        return archive;
    }
}
