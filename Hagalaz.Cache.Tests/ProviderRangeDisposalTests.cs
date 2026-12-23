using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Abstractions.Model;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Abstractions.Types.Factories;
using Hagalaz.Cache.Types.Data;
using Hagalaz.Cache.Types.Providers;
using NSubstitute;
using Xunit;

namespace Hagalaz.Cache.Tests;

public sealed class ProviderRangeDisposalTests
{
    [Fact]
    public void GenericRange_DisposesArchivesOnSwitchAndAfterRangeHook()
    {
        var fixture = CreateTwoArchiveFixture(20);
        var firstType = Substitute.For<IQuestType>();
        var secondType = Substitute.For<IQuestType>();
        var codec = Substitute.For<ITypeCodec<IQuestType>>();
        codec.Decode(127, fixture.FirstMember).Returns(firstType);
        codec.Decode(128, fixture.SecondMember).Returns(secondType);
        var hook = Substitute.For<ITypeEventHook<IQuestType>>();
        var provider = new TypeProvider<IQuestType, AnimationTypeData>(
            fixture.Cache,
            Substitute.For<ITypeFactory<IQuestType>>(),
            codec,
            hook);

        var result = provider.GetRange(127, 129);

        AssertSuccessfulRange(result, new[] { firstType, secondType }, fixture, provider, hook);
    }

    [Fact]
    public void NpcRange_DisposesCurrentAndPreviousArchivesWhenDecodingThrows()
    {
        var fixture = CreateTwoArchiveFixture(18);
        var failure = new InvalidDataException("corrupt NPC definition");
        var codec = Substitute.For<INpcTypeCodec>();
        codec.Decode(127, fixture.FirstMember).Returns(Substitute.For<INpcType>());
        codec.Decode(128, fixture.SecondMember).Returns(_ => throw failure);
        var hook = Substitute.For<ITypeEventHook<INpcType>>();
        var provider = new NpcTypeProvider(
            fixture.Cache,
            codec,
            Substitute.For<ITypeFactory<INpcType>>(),
            hook);

        var actual = Assert.Throws<InvalidDataException>(() => provider.GetRange(127, 129));

        Assert.Same(failure, actual);
        AssertArchivesDisposed(fixture);
        hook.DidNotReceive().AfterDecode(provider, Arg.Any<INpcType[]>());
    }

    [Fact]
    public void NpcRange_PreservesBatchedResultsAndHookFrequencyWhileDisposingArchives()
    {
        var fixture = CreateTwoArchiveFixture(18);
        var firstType = Substitute.For<INpcType>();
        var secondType = Substitute.For<INpcType>();
        var codec = Substitute.For<INpcTypeCodec>();
        codec.Decode(127, fixture.FirstMember).Returns(firstType);
        codec.Decode(128, fixture.SecondMember).Returns(secondType);
        var hook = Substitute.For<ITypeEventHook<INpcType>>();
        var provider = new NpcTypeProvider(
            fixture.Cache,
            codec,
            Substitute.For<ITypeFactory<INpcType>>(),
            hook);

        var result = provider.GetRange(127, 129);

        AssertSuccessfulRange(result, new[] { firstType, secondType }, fixture, provider, hook);
    }

    [Fact]
    public void GenericRange_DisposesPreviousArchiveWhenNextArchiveLoadThrows()
    {
        var fixture = CreateTwoArchiveFixture(20);
        var failure = new FileNotFoundException("next archive missing");
        fixture.Cache.ReadArchive(20, 1).Returns(_ => throw failure);
        var codec = Substitute.For<ITypeCodec<IQuestType>>();
        codec.Decode(127, fixture.FirstMember).Returns(Substitute.For<IQuestType>());
        var provider = new TypeProvider<IQuestType, AnimationTypeData>(
            fixture.Cache,
            Substitute.For<ITypeFactory<IQuestType>>(),
            codec);

        var actual = Assert.Throws<FileNotFoundException>(() => provider.GetRange(127, 129));

        Assert.Same(failure, actual);
        fixture.FirstArchive.Received(1).Dispose();
        Assert.True(fixture.FirstMember.IsDisposed);
    }

    [Fact]
    public void GenericRange_DisposesFinalArchiveWhenRangeHookThrows()
    {
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(20).Returns(_ => ReferenceTableWithMappings((0, 0, 3)));
        var member = new MemoryStreamSpy();
        var archive = ArchiveWithMember(3, member);
        cache.ReadArchive(20, 0).Returns(archive);
        var codec = Substitute.For<ITypeCodec<IQuestType>>();
        codec.Decode(0, member).Returns(Substitute.For<IQuestType>());
        var hook = Substitute.For<ITypeEventHook<IQuestType>>();
        var failure = new InvalidOperationException("range hook failed");
        hook.When(current => current.AfterDecode(Arg.Any<ITypeProvider<IQuestType>>(), Arg.Any<IQuestType[]>()))
            .Do(_ => throw failure);
        var provider = new TypeProvider<IQuestType, AnimationTypeData>(
            cache,
            Substitute.For<ITypeFactory<IQuestType>>(),
            codec,
            hook);

        var actual = Assert.Throws<InvalidOperationException>(() => provider.GetRange(0, 1));

        Assert.Same(failure, actual);
        archive.Received(1).Dispose();
        Assert.True(member.IsDisposed);
    }

    private static IArchive ArchiveWithMember(int physicalIndex, MemoryStreamSpy member)
    {
        var archive = Substitute.For<IArchive>();
        archive.GetEntry(physicalIndex).Returns(member);
        archive.When(current => current.Dispose()).Do(_ => member.Dispose());
        return archive;
    }

    private static RangeArchiveFixture CreateTwoArchiveFixture(int indexId)
    {
        var cache = Substitute.For<ICacheAPI>();
        cache.ReadReferenceTable(indexId).Returns(_ => ReferenceTableWithMappings((0, 127, 3), (1, 0, 4)));
        var firstMember = new MemoryStreamSpy();
        var secondMember = new MemoryStreamSpy();
        var firstArchive = ArchiveWithMember(3, firstMember);
        var secondArchive = ArchiveWithMember(4, secondMember);
        cache.ReadArchive(indexId, 0).Returns(firstArchive);
        cache.ReadArchive(indexId, 1).Returns(secondArchive);
        return new RangeArchiveFixture(cache, firstMember, secondMember, firstArchive, secondArchive);
    }

    private static void AssertSuccessfulRange<T>(
        T[] actual,
        T[] expected,
        RangeArchiveFixture fixture,
        ITypeProvider<T> provider,
        ITypeEventHook<T> hook)
        where T : IType
    {
        Assert.Equal(expected, actual);
        AssertArchivesDisposed(fixture);
        hook.Received(1).AfterDecode(provider, Arg.Is<T[]>(types => types != null && types.Length == 2));
    }

    private static void AssertArchivesDisposed(RangeArchiveFixture fixture)
    {
        fixture.FirstArchive.Received(1).Dispose();
        fixture.SecondArchive.Received(1).Dispose();
        Assert.True(fixture.FirstMember.IsDisposed);
        Assert.True(fixture.SecondMember.IsDisposed);
    }

    private static IReferenceTable ReferenceTableWithMappings(params (int ArchiveId, int ChildId, int PhysicalIndex)[] mappings)
    {
        var table = Substitute.For<IReferenceTable>();
        foreach (var (archiveId, childId, physicalIndex) in mappings)
        {
            table.GetEntry(archiveId).Returns(Substitute.For<IReferenceTableEntry>());
            var child = Substitute.For<IReferenceTableChildEntry>();
            child.Index.Returns(physicalIndex);
            table.GetEntry(archiveId, childId).Returns(child);
        }

        return table;
    }

    private sealed record RangeArchiveFixture(
        ICacheAPI Cache,
        MemoryStreamSpy FirstMember,
        MemoryStreamSpy SecondMember,
        IArchive FirstArchive,
        IArchive SecondArchive);
}
