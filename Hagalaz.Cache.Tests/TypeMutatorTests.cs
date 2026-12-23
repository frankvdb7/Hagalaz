using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Abstractions.Model;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Logic.Codecs;
using Hagalaz.Cache.Types;
using Hagalaz.Cache.Types.Data;
using NSubstitute;
using Xunit;

namespace Hagalaz.Cache.Tests;

public sealed class TypeMutatorTests
{
    private const int Npc = 300;

    [Fact]
    public void Read_DecodesTheStoredEntry()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        cache.Store(Npc, Encode(new NpcTypeCodec(), new NpcType(Npc) { Name = "Guard", CombatLevel = 21 }));

        var read = Mutator(cache).Read(Npc);

        Assert.True(read.IsSuccess);
        Assert.Equal("Guard", read.Value.Name);
    }

    [Fact]
    public void Read_ReportsAMissingEntryAsAbsent()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        var read = Mutator(cache).Read(Npc);

        Assert.True(read.HasError<TypeAbsentError>());
    }

    [Fact]
    public void Read_ReportsAnUndecodableEntryAsUnreadable()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        cache.Store(Npc, []);

        var read = ByteMutator(cache).Read(Npc);

        Assert.True(read.HasError<TypeUnreadableError>());
    }

    [Fact]
    public void Mutate_WritesTheChangedEntry()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        cache.Store(Npc, Encode(new NpcTypeCodec(), new NpcType(Npc) { Name = "Guard", CombatLevel = 21 }));

        var result = Mutator(cache).Mutate(Npc, npc => npc.CombatLevel = 40);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, cache.Writes);
        var stored = Decode(new NpcTypeCodec(), cache.Stored(Npc));
        Assert.Equal(40, stored.CombatLevel);
        Assert.Equal("Guard", stored.Name);
    }

    [Fact]
    public void Mutate_DoesNotWriteAnUnchangedEditEvenWhenTheStoredBytesAreNotCanonical()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        // Decodes to the same value as its canonical encoding [5], like a stored item whose opcodes are in another order.
        cache.Store(Npc, [5, 99]);

        var result = ByteMutator(cache).Mutate(Npc, type => type.Count = 5);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, cache.Writes);
    }

    [Fact]
    public void Mutate_PersistsNoValuesDerivedForTheGameFromNoteTemplates()
    {
        var codec = new ItemTypeCodec();
        using var cache = new FakeTypeCache(new ItemTypeData());
        cache.Store(20139, Encode(codec, new ItemType(20139) { Name = "Stored name", NoteId = 20140, NoteTemplateId = 799, Value = 50 }));

        var result = new TypeMutator<IItemType>(cache.Api, codec, new ItemTypeData()).Mutate(20139, item => ((ItemType)item).Value = 75);

        Assert.True(result.IsSuccess);
        var stored = (ItemType)codec.Decode(20139, new MemoryStream(cache.Stored(20139)));
        Assert.Equal("Stored name", stored.Name);
        Assert.Equal(75, stored.Value);
        Assert.Equal(799, stored.NoteTemplateId);
    }

    [Fact]
    public void Mutate_ThrowsAndWritesNothingWhenTheEncodingIsNotStable()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        cache.Store(Npc, [1]);
        var mutator = new TypeMutator<CountedType>(cache.Api, new ByteCodec(drift: 1), new NpcTypeData());

        Assert.Throws<InvalidOperationException>(() => mutator.Mutate(Npc, type => type.Count++));
        Assert.Equal(0, cache.Writes);
    }

    [Fact]
    public void Mutate_WritesNothingForAMissingOrUndecodableEntry()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        cache.Store(Npc + 1, []);
        var mutator = ByteMutator(cache);

        Assert.True(mutator.Mutate(Npc, type => type.Count = 40).HasError<TypeAbsentError>());
        Assert.True(mutator.Mutate(Npc + 1, type => type.Count = 40).HasError<TypeUnreadableError>());
        Assert.Equal(0, cache.Writes);
    }

    [Fact]
    public void Replace_WritesTheReplacementOverAnUndecodableEntry()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        cache.Store(Npc, []);

        var result = ByteMutator(cache).Replace(Npc, new CountedType(Npc) { Count = 9 });

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 9 }, cache.Stored(Npc));
    }

    [Fact]
    public void Replace_WritesTheReplacementOverAnEntryThatDecodesButCannotBeEncoded()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        cache.Store(Npc, [200]);

        var result = new TypeMutator<CountedType>(cache.Api, new ByteCodec(maximumEncodable: 100), new NpcTypeData())
            .Replace(Npc, new CountedType(Npc) { Count = 9 });

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 9 }, cache.Stored(Npc));
    }

    [Fact]
    public void Replace_ReportsAMissingEntryAsAbsentWithoutWriting()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());

        var result = Mutator(cache).Replace(Npc, new NpcType(Npc) { Name = "Replacement" });

        Assert.True(result.HasError<TypeAbsentError>());
        Assert.Equal(0, cache.Writes);
    }

    [Fact]
    public void Replace_DoesNotWriteAReplacementEqualToTheStoredEntry()
    {
        using var cache = new FakeTypeCache(new NpcTypeData());
        cache.Store(Npc, Encode(new NpcTypeCodec(), new NpcType(Npc) { Name = "Guard" }));

        var result = Mutator(cache).Replace(Npc, new NpcType(Npc) { Name = "Guard" });

        Assert.True(result.IsSuccess);
        Assert.Equal(0, cache.Writes);
    }

    private static TypeMutator<INpcType> Mutator(FakeTypeCache cache) => new(cache.Api, new NpcTypeCodec(), new NpcTypeData());

    private static TypeMutator<CountedType> ByteMutator(FakeTypeCache cache) => new(cache.Api, new ByteCodec(), new NpcTypeData());

    private static byte[] Encode<T>(ITypeCodec<T> codec, T type) where T : IType
    {
        using var encoded = codec.Encode(type);
        return encoded.ToArray();
    }

    private static INpcType Decode(ITypeCodec<INpcType> codec, byte[] data) => codec.Decode(Npc, new MemoryStream(data));

    /// <summary>A definition type index whose members are stored at the position equal to their member ID.</summary>
    private sealed class FakeTypeCache : IDisposable
    {
        private readonly Hagalaz.Cache.Abstractions.Types.Data.ITypeData _typeData;
        private readonly Dictionary<(int Archive, int Entry), byte[]> _members = new();

        public FakeTypeCache(Hagalaz.Cache.Abstractions.Types.Data.ITypeData typeData)
        {
            _typeData = typeData;
            var api = Substitute.For<ICacheAPI>();
            api.ReadReferenceTable(typeData.IndexId).Returns(_ =>
            {
                var table = Substitute.For<IReferenceTable>();
                table.GetEntry(Arg.Any<int>(), Arg.Any<int>()).Returns(callInfo =>
                {
                    var archive = callInfo.ArgAt<int>(0);
                    var entry = callInfo.ArgAt<int>(1);
                    if (!_members.ContainsKey((archive, entry)))
                    {
                        return null;
                    }

                    var child = Substitute.For<IReferenceTableChildEntry>();
                    child.Index.Returns(entry);
                    return child;
                });
                return table;
            });
            api.Read(typeData.IndexId, Arg.Any<int>(), Arg.Any<int>())
                .Returns(callInfo => new MemoryStream(_members[(callInfo.ArgAt<int>(1), callInfo.ArgAt<int>(2))]));
            api.When(cache => cache.ReplaceArchiveMember(typeData.IndexId, Arg.Any<int>(), Arg.Any<int>(), Arg.Any<ReadOnlyMemory<byte>>()))
                .Do(callInfo =>
                {
                    Writes++;
                    _members[(callInfo.ArgAt<int>(1), callInfo.ArgAt<int>(2))] = callInfo.ArgAt<ReadOnlyMemory<byte>>(3).ToArray();
                });
            Api = api;
        }

        public ICacheAPI Api { get; }
        public int Writes { get; private set; }

        public void Store(int typeId, byte[] data) => _members[(_typeData.GetArchiveId(typeId), _typeData.GetArchiveEntryId(typeId))] = data;
        public byte[] Stored(int typeId) => _members[(_typeData.GetArchiveId(typeId), _typeData.GetArchiveEntryId(typeId))];

        public void Dispose()
        {
            foreach (var call in Api.ReceivedCalls())
            {
                var name = call.GetMethodInfo().Name;
                var args = call.GetArguments();
                Assert.True(
                    (name, args.Length) is (nameof(ICacheAPI.ReadReferenceTable), 1)
                        or (nameof(ICacheAPI.Read), 3)
                        or (nameof(ICacheAPI.ReplaceArchiveMember), 4)
                    && Equals(args[0], (int)_typeData.IndexId),
                    $"Unexpected ICacheAPI call: {name}({string.Join(", ", args)})");
            }
        }
    }

    private sealed class CountedType(int id) : IType
    {
        public int Id { get; } = id;
        public int Count { get; set; }
    }

    /// <summary>
    /// Stores a count as its first byte and ignores the rest; <paramref name="drift"/> makes re-encoding never match, and counts
    /// above <paramref name="maximumEncodable"/> decode but cannot be encoded, like a sprite whose palette index 0 is visible.
    /// </summary>
    private sealed class ByteCodec(int drift = 0, int maximumEncodable = byte.MaxValue) : ITypeCodec<CountedType>
    {
        public CountedType Decode(int id, MemoryStream stream) =>
            new(id) { Count = (stream.ReadByte() is var value and >= 0 ? value : throw new EndOfStreamException()) + drift };

        public MemoryStream Encode(CountedType instance) => instance.Count <= maximumEncodable
            ? new([(byte)instance.Count])
            : throw new ArgumentException("The count cannot be encoded.");
    }
}
