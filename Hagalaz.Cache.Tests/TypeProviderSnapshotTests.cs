using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Abstractions.Model;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Abstractions.Types.Factories;
using Hagalaz.Cache.Models;
using Hagalaz.Cache.Types;
using Hagalaz.Cache.Types.Data;
using Hagalaz.Cache.Types.Hooks;
using Hagalaz.Cache.Types.Providers;
using NSubstitute;
using Xunit;

namespace Hagalaz.Cache.Tests;

public sealed class TypeProviderSnapshotTests
{
    [Fact]
    public void GenericGet_UsesPhysicalMemberAndKeepsFallbackCustomDelegationAndHookFrequency()
    {
        var cache = Substitute.For<ICacheAPI>();
        var table = ReferenceTableWithChild(35, 10, 11);
        cache.ReadReferenceTable(2).Returns(table);
        var firstStream = new MemoryStreamSpy();
        var secondStream = new MemoryStreamSpy();
        cache.Read(2, 35, 11).Returns(firstStream, secondStream);

        var first = Substitute.For<IQuestType>();
        var second = Substitute.For<IQuestType>();
        var codec = Substitute.For<ITypeCodec<IQuestType>>();
        codec.Decode(10, Arg.Any<MemoryStream>()).Returns(first, second);
        var factory = Substitute.For<ITypeFactory<IQuestType>>();
        var hook = Substitute.For<ITypeEventHook<IQuestType>>();
        var provider = new TypeProvider<IQuestType, QuestTypeData>(cache, factory, codec, hook);

        Assert.Same(first, provider.Get(10));
        Assert.Same(second, provider.Get(10));
        Assert.True(firstStream.IsDisposed);
        Assert.True(secondStream.IsDisposed);
        cache.Received(2).Read(2, 35, 11);
        hook.Received(2).AfterDecode(provider, Arg.Is<IQuestType[]>(types => types != null && types.Length == 1));

        var fallback = Substitute.For<IQuestType>();
        table = ReferenceTableWithChild(35, 10, null);
        cache.ReadReferenceTable(2).Returns(table);
        factory.CreateType(10).Returns(fallback);
        Assert.Same(fallback, provider.Get(10));
        cache.Received(2).Read(2, 35, Arg.Any<int>());
        hook.Received(2).AfterDecode(provider, Arg.Any<IQuestType[]>());

        var customType = Substitute.For<IQuestType>();
        var customProvider = Substitute.For<ITypeProvider<IQuestType>>();
        customProvider.Get(10).Returns(customType);
        var delegated = new TypeProvider<IQuestType, QuestTypeData>(cache, factory, codec, hook, customProvider);
        Assert.Same(customType, delegated.Get(10));
        cache.Received(3).ReadReferenceTable(2);
        customProvider.Received(1).Get(10);
    }

    [Fact]
    public void GenericGetAndRange_ThrowForAbsentParentAndGetFallsBackForAbsentChild()
    {
        const int typeId = 10;
        var typeData = new QuestTypeData();
        var archiveId = typeData.GetArchiveId(typeId);
        var childId = typeData.GetArchiveEntryId(typeId);
        var absentParent = ReferenceTableWithoutArchive(archiveId);
        var absentChild = ReferenceTableWithArchiveWithoutChild(archiveId, childId);
        Assert.Null(absentParent.GetEntry(archiveId));
        Assert.NotNull(absentChild.GetEntry(archiveId));
        Assert.Null(absentChild.GetEntry(archiveId, childId));

        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(2).Returns(absentParent);
        cache.ReadArchive(2, archiveId).Returns(_ => throw new FileNotFoundException());
        var fallback = Substitute.For<IQuestType>();
        var factory = Substitute.For<ITypeFactory<IQuestType>>();
        factory.CreateType(typeId).Returns(fallback);
        var provider = new TypeProvider<IQuestType, QuestTypeData>(
            cache,
            factory,
            Substitute.For<ITypeCodec<IQuestType>>());

        Assert.Throws<FileNotFoundException>(() => provider.Get(typeId));
        Assert.Throws<FileNotFoundException>(() => provider.GetRange(typeId, typeId + 1));
        cache.Received(1).ReadArchive(2, archiveId);
        cache.DidNotReceive().Read(2, archiveId, Arg.Any<int>());
        factory.DidNotReceive().CreateType(typeId);

        cache.ReadReferenceTable(2).Returns(absentChild);
        Assert.Same(fallback, provider.Get(typeId));

        cache.DidNotReceive().Read(2, archiveId, Arg.Any<int>());
        factory.Received(1).CreateType(typeId);
    }

    [Fact]
    public void SpriteGet_RequiresParentArchiveAndFallsBackForAbsentChild()
    {
        const int spriteId = 5;
        const int childId = 0;
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(8).Returns(
            ReferenceTableWithoutArchive(spriteId),
            ReferenceTableWithArchiveWithoutChild(spriteId, childId));
        var fallback = Substitute.For<ISpriteType>();
        var factory = Substitute.For<ITypeFactory<ISpriteType>>();
        factory.CreateType(spriteId).Returns(fallback);
        var provider = new SpriteTypeProvider(
            cache,
            Substitute.For<ISpriteTypeCodec>(),
            factory);

        Assert.Throws<FileNotFoundException>(() => provider.Get(spriteId));
        Assert.Same(fallback, provider.Get(spriteId));

        cache.Received(2).ReadReferenceTable(8);
        cache.DidNotReceive().Read(8, spriteId, Arg.Any<int>());
        factory.Received(1).CreateType(spriteId);
    }

    [Fact]
    public void ItemGet_PreservesFactoryFallbackWhenParentArchiveIsAbsent()
    {
        const int itemId = 259;
        var typeData = new ItemTypeData();
        var archiveId = typeData.GetArchiveId(itemId);
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(typeData.IndexId).Returns(ReferenceTableWithoutArchive(archiveId));
        var fallback = Substitute.For<IItemType>();
        var factory = Substitute.For<ITypeFactory<IItemType>>();
        factory.CreateType(itemId).Returns(fallback);
        var provider = new ItemTypeProvider(cache, Substitute.For<IItemTypeCodec>(), factory);

        Assert.Same(fallback, provider.Get(itemId));

        cache.DidNotReceive().Read(typeData.IndexId, archiveId, Arg.Any<int>());
        factory.Received(1).CreateType(itemId);
    }

    [Fact]
    public void NpcAndObjectGet_PreserveFactoryFallbackWhenParentArchiveIsAbsent()
    {
        const int npcId = 133;
        const int objectId = 259;
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(18).Returns(ReferenceTableWithoutArchive(1));
        cache.ReadReferenceTable(16).Returns(ReferenceTableWithoutArchive(1));
        var npcFallback = Substitute.For<INpcType>();
        var objectFallback = Substitute.For<IObjectType>();
        var npcFactory = Substitute.For<ITypeFactory<INpcType>>();
        npcFactory.CreateType(npcId).Returns(npcFallback);
        var objectFactory = Substitute.For<ITypeFactory<IObjectType>>();
        objectFactory.CreateType(objectId).Returns(objectFallback);
        var npcProvider = new NpcTypeProvider(cache, Substitute.For<INpcTypeCodec>(), npcFactory);
        var objectProvider = new ObjectTypeProvider(cache, Substitute.For<IObjectTypeCodec>(), objectFactory);

        Assert.Same(npcFallback, npcProvider.Get(npcId));
        Assert.Same(objectFallback, objectProvider.Get(objectId));

        cache.DidNotReceive().Read(18, 1, Arg.Any<int>());
        cache.DidNotReceive().Read(16, 1, Arg.Any<int>());
        npcFactory.Received(1).CreateType(npcId);
        objectFactory.Received(1).CreateType(objectId);
    }

    [Fact]
    public void ItemNpcAndObjectGet_FallBackForMissingChildMappings()
    {
        const int itemId = 259;
        const int npcId = 133;
        const int objectId = 259;
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(19).Returns(_ => ReferenceTableWithChild(1, 3, null));
        cache.ReadReferenceTable(18).Returns(_ => ReferenceTableWithChild(1, 5, null));
        cache.ReadReferenceTable(16).Returns(_ => ReferenceTableWithChild(1, 3, null));
        var itemFallback = Substitute.For<IItemType>();
        var npcFallback = Substitute.For<INpcType>();
        var objectFallback = Substitute.For<IObjectType>();
        var itemFactory = Substitute.For<ITypeFactory<IItemType>>();
        var npcFactory = Substitute.For<ITypeFactory<INpcType>>();
        var objectFactory = Substitute.For<ITypeFactory<IObjectType>>();
        itemFactory.CreateType(itemId).Returns(itemFallback);
        npcFactory.CreateType(npcId).Returns(npcFallback);
        objectFactory.CreateType(objectId).Returns(objectFallback);
        var itemProvider = new ItemTypeProvider(cache, Substitute.For<IItemTypeCodec>(), itemFactory);
        var npcProvider = new NpcTypeProvider(cache, Substitute.For<INpcTypeCodec>(), npcFactory);
        var objectProvider = new ObjectTypeProvider(cache, Substitute.For<IObjectTypeCodec>(), objectFactory);

        Assert.Same(itemFallback, itemProvider.Get(itemId));
        Assert.Same(npcFallback, npcProvider.Get(npcId));
        Assert.Same(objectFallback, objectProvider.Get(objectId));

        cache.DidNotReceive().Read(19, 1, Arg.Any<int>());
        cache.DidNotReceive().Read(18, 1, Arg.Any<int>());
        cache.DidNotReceive().Read(16, 1, Arg.Any<int>());
        itemFactory.Received(1).CreateType(itemId);
        npcFactory.Received(1).CreateType(npcId);
        objectFactory.Received(1).CreateType(objectId);
    }

    [Fact]
    public void ItemGet_RealRelationshipHookResolvesRelatedItemsThroughTheOwningProvider()
    {
        const int itemId = 259;
        const int noteId = 2;
        const int noteTemplateId = 1;
        var table = ReferenceTableWithMappings((1, 3, 7), (0, noteId, 8), (0, noteTemplateId, 9));
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(19).Returns(table);
        var rootStream = new MemoryStreamSpy();
        var noteStream = new MemoryStreamSpy();
        var templateStream = new MemoryStreamSpy();
        cache.Read(19, 1, 7).Returns(rootStream);
        cache.Read(19, 0, 8).Returns(noteStream);
        cache.Read(19, 0, 9).Returns(templateStream);

        var root = Substitute.For<IItemType>();
        root.NoteId.Returns(noteId);
        root.NoteTemplateId.Returns(noteTemplateId);
        root.LendTemplateId.Returns(-1);
        root.BoughtTemplateId.Returns(-1);
        var note = ItemWithoutRelationships();
        var template = ItemWithoutRelationships();
        var decodedById = new Dictionary<int, IItemType>
        {
            [itemId] = root,
            [noteId] = note,
            [noteTemplateId] = template
        };
        var codec = Substitute.For<IItemTypeCodec>();
        codec.Decode(Arg.Any<int>(), Arg.Any<MemoryStream>())
            .Returns(callInfo => decodedById[callInfo.ArgAt<int>(0)]);
        var provider = new ItemTypeProvider(cache, codec, Substitute.For<ITypeFactory<IItemType>>(), new ItemTypeEventHook());

        Assert.Same(root, provider.Get(itemId));

        root.Received(1).MakeNote(note, template);
        Assert.True(rootStream.IsDisposed);
        Assert.True(noteStream.IsDisposed);
        Assert.True(templateStream.IsDisposed);
        cache.Received(1).Read(19, 1, 7);
        cache.Received(1).Read(19, 0, 8);
        cache.Received(1).Read(19, 0, 9);
    }

    [Fact]
    public void GenericGet_PropagatesMappedArchiveFailuresWithoutFactoryFallback()
    {
        const int typeId = 10;
        const int physicalMemberId = 3;
        var typeData = new QuestTypeData();
        var archiveId = typeData.GetArchiveId(typeId);
        var childId = typeData.GetArchiveEntryId(typeId);
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(2)
            .Returns(ReferenceTableWithMappedChild(archiveId, childId, physicalMemberId));
        cache.Read(2, archiveId, physicalMemberId).Returns(
            _ => throw new FileNotFoundException(),
            _ => throw new InvalidDataException());
        var factory = Substitute.For<ITypeFactory<IQuestType>>();
        var provider = new TypeProvider<IQuestType, QuestTypeData>(
            cache,
            factory,
            Substitute.For<ITypeCodec<IQuestType>>());

        Assert.Throws<FileNotFoundException>(() => provider.Get(typeId));
        Assert.Throws<InvalidDataException>(() => provider.Get(typeId));

        cache.Received(2).Read(2, archiveId, physicalMemberId);
        factory.DidNotReceive().CreateType(typeId);
    }

    [Fact]
    public void GenericGetRange_KeepsArchiveBatchReadAndSingleHookCall()
    {
        var cache = Substitute.For<ICacheAPI>();
        var table = ReferenceTableWithChild(35, 8, 3);
        table.GetEntry(35, 9).Returns(_ => CreateChild(5));
        cache.ReadReferenceTable(2).Returns(table);
        var archive = Substitute.For<IArchive>();
        using var firstMember = new MemoryStream([1]);
        using var secondMember = new MemoryStream([2]);
        archive.GetEntry(3).Returns(firstMember);
        archive.GetEntry(5).Returns(secondMember);
        cache.ReadArchive(2, 35).Returns(archive);
        var first = Substitute.For<IQuestType>();
        var second = Substitute.For<IQuestType>();
        var codec = Substitute.For<ITypeCodec<IQuestType>>();
        codec.Decode(8, Arg.Any<MemoryStream>()).Returns(first);
        codec.Decode(9, Arg.Any<MemoryStream>()).Returns(second);
        var hook = Substitute.For<ITypeEventHook<IQuestType>>();
        var provider = new TypeProvider<IQuestType, QuestTypeData>(
            cache,
            Substitute.For<ITypeFactory<IQuestType>>(),
            codec,
            hook);

        var result = provider.GetRange(8, 10);

        Assert.Equal(new[] { first, second }, result);
        archive.Received(1).GetEntry(3);
        archive.Received(1).GetEntry(5);
        cache.Received(1).ReadArchive(2, 35);
        cache.DidNotReceive().Read(2, 35, Arg.Any<int>());
        hook.Received(1).AfterDecode(provider, Arg.Is<IQuestType[]>(types => types != null && types.Length == 2));
    }

    [Fact]
    public void ObjectGet_UsesPhysicalMemberAndProducesFreshDefinitions()
    {
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(16).Returns(_ => ReferenceTableWithChild(1, 3, 7));
        var streams = new[] { new MemoryStreamSpy(), new MemoryStreamSpy() };
        cache.Read(16, 1, 7).Returns(streams[0], streams[1]);
        var first = new ObjectType(259) { Name = "cache" };
        var second = new ObjectType(259) { Name = "cache" };
        var decoded = new Queue<IObjectType>([first, second]);
        var codec = Substitute.For<IObjectTypeCodec>();
        codec.Decode(259, Arg.Any<MemoryStream>()).Returns(_ => decoded.Dequeue());
        var hook = Substitute.For<ITypeEventHook<IObjectType>>();
        var provider = new ObjectTypeProvider(cache, codec, Substitute.For<ITypeFactory<IObjectType>>(), hook);

        var actualFirst = provider.Get(259);
        var actualSecond = provider.Get(259);
        ((ObjectType)actualFirst).Name = "database override";

        Assert.NotSame(actualFirst, actualSecond);
        Assert.Equal("cache", actualSecond.Name);
        Assert.All(streams, stream => Assert.True(stream.IsDisposed));
        cache.Received(2).Read(16, 1, 7);
        hook.Received(2).AfterDecode(provider, Arg.Is<IObjectType[]>(types => types != null && types.Length == 1));
    }

    [Fact]
    public void ItemGet_UsesPhysicalMember()
    {
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(19).Returns(_ => ReferenceTableWithChild(1, 3, 9));
        var stream = new MemoryStreamSpy();
        cache.Read(19, 1, 9).Returns(stream);
        var decoded = Substitute.For<IItemType>();
        var codec = Substitute.For<IItemTypeCodec>();
        codec.Decode(259, stream).Returns(decoded);
        var hook = Substitute.For<ITypeEventHook<IItemType>>();
        var provider = new ItemTypeProvider(cache, codec, Substitute.For<ITypeFactory<IItemType>>(), hook);

        Assert.Same(decoded, provider.Get(259));

        Assert.True(stream.IsDisposed);
        cache.Received(1).Read(19, 1, 9);
        hook.Received(1).AfterDecode(provider, Arg.Is<IItemType[]>(types => types != null && types.Length == 1));
    }

    [Fact]
    public void NpcGet_UsesPhysicalMember()
    {
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(18).Returns(_ => ReferenceTableWithChild(1, 5, 6));
        var stream = new MemoryStreamSpy();
        cache.Read(18, 1, 6).Returns(stream);
        var decoded = Substitute.For<INpcType>();
        var codec = Substitute.For<INpcTypeCodec>();
        codec.Decode(133, stream).Returns(decoded);
        var hook = Substitute.For<ITypeEventHook<INpcType>>();
        var provider = new NpcTypeProvider(cache, codec, Substitute.For<ITypeFactory<INpcType>>(), hook);

        Assert.Same(decoded, provider.Get(133));

        Assert.True(stream.IsDisposed);
        cache.Received(1).Read(18, 1, 6);
        hook.Received(1).AfterDecode(provider, Arg.Is<INpcType[]>(types => types != null && types.Length == 1));
    }

    [Fact]
    public void SpriteGet_UsesPhysicalMember()
    {
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(8).Returns(_ => ReferenceTableWithChild(5, 0, 13));
        var stream = new MemoryStreamSpy();
        cache.Read(8, 5, 13).Returns(stream);
        var decoded = Substitute.For<ISpriteType>();
        var codec = Substitute.For<ISpriteTypeCodec>();
        codec.Decode(5, stream).Returns(decoded);
        var hook = Substitute.For<ITypeEventHook<ISpriteType>>();
        var provider = new SpriteTypeProvider(cache, codec, Substitute.For<ITypeFactory<ISpriteType>>(), hook);

        Assert.Same(decoded, provider.Get(5));

        Assert.True(stream.IsDisposed);
        cache.Received(1).Read(8, 5, 13);
        hook.Received(1).AfterDecode(provider, Arg.Is<ISpriteType[]>(types => types != null && types.Length == 1));
    }

    [Fact]
    public void SpriteGetRange_DisposesEarlierSpritesWhenLaterDecodeFails()
    {
        const int firstSpriteId = 5;
        const int secondSpriteId = 6;
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(8)
            .Returns(_ => ReferenceTableWithMappings((firstSpriteId, 0, 13), (secondSpriteId, 0, 14)));
        var firstStream = new MemoryStreamSpy();
        var secondStream = new MemoryStreamSpy();
        cache.Read(8, firstSpriteId, 13).Returns(firstStream);
        cache.Read(8, secondSpriteId, 14).Returns(secondStream);
        var firstSprite = Substitute.For<ISpriteType>();
        var decodingFailure = new InvalidDataException("corrupt sprite");
        var codec = Substitute.For<ISpriteTypeCodec>();
        codec.Decode(Arg.Any<int>(), Arg.Any<MemoryStream>()).Returns(
            _ => firstSprite,
            _ => throw decodingFailure);
        var provider = new SpriteTypeProvider(
            cache,
            codec,
            Substitute.For<ITypeFactory<ISpriteType>>());

        var actualFailure = Assert.Throws<InvalidDataException>(() => provider.GetRange(firstSpriteId, secondSpriteId + 1));

        Assert.Same(decodingFailure, actualFailure);
        codec.Received(2).Decode(Arg.Any<int>(), Arg.Any<MemoryStream>());
        firstSprite.Received(1).Dispose();
        Assert.True(firstStream.IsDisposed);
        Assert.True(secondStream.IsDisposed);
    }

    private static IReferenceTable ReferenceTableWithChild(int archiveId, int childId, int? physicalIndex)
    {
        var table = Substitute.For<IReferenceTable>();
        table.GetEntry(archiveId).Returns(Substitute.For<IReferenceTableEntry>());
        table.GetEntry(archiveId, childId).Returns(_ => physicalIndex is not null ? CreateChild(physicalIndex.Value) : null);
        return table;
    }

    private static IReferenceTable ReferenceTableWithMappings(params (int ArchiveId, int ChildId, int PhysicalIndex)[] mappings)
    {
        var table = Substitute.For<IReferenceTable>();
        foreach (var (archiveId, childId, physicalIndex) in mappings)
        {
            table.GetEntry(archiveId).Returns(Substitute.For<IReferenceTableEntry>());
            table.GetEntry(archiveId, childId).Returns(_ => CreateChild(physicalIndex));
        }

        return table;
    }

    private static IItemType ItemWithoutRelationships()
    {
        var item = Substitute.For<IItemType>();
        item.NoteTemplateId.Returns(-1);
        item.LendTemplateId.Returns(-1);
        item.BoughtTemplateId.Returns(-1);
        return item;
    }

    private static ReferenceTable ReferenceTableWithoutArchive(int archiveId) =>
        new(7, 1, 0, archiveId + 1);

    private static ReferenceTable ReferenceTableWithArchiveWithoutChild(int archiveId, int childId)
    {
        var table = ReferenceTableWithoutArchive(archiveId);
        var archive = new ReferenceTableEntry(archiveId);
        archive.InitializeEntries(childId + 1);
        table.AddEntry(archiveId, archive);
        return table;
    }

    private static ReferenceTable ReferenceTableWithMappedChild(int archiveId, int childId, int physicalIndex)
    {
        var table = ReferenceTableWithArchiveWithoutChild(archiveId, childId);
        table.GetEntry(archiveId)!.AddEntry(childId, new ReferenceTableChildEntry(physicalIndex));
        return table;
    }

    private static IReferenceTableChildEntry CreateChild(int physicalIndex)
    {
        var child = Substitute.For<IReferenceTableChildEntry>();
        child.Index.Returns(physicalIndex);
        return child;
    }
}
