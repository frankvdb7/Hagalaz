using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Abstractions.Model;
using Hagalaz.Cache.Logic.Codecs;
using Hagalaz.Cache.Models;
using Hagalaz.Cache.Types.Providers;
using NSubstitute;
using Xunit;

namespace Hagalaz.Cache.Tests;

public sealed class ReferenceTableProviderTests
{
    [Fact]
    public void ReadReferenceTable_DecodesASeparateTableForEveryCall()
    {
        var store = Substitute.For<IFileStore>();
        var containerDecoder = Substitute.For<IContainerDecoder>();
        var codec = new ReferenceTableCodec();
        var encodedTables = new[] { EncodeTable(codec, 1), EncodeTable(codec, 2) };
        var decodeCount = 0;

        store.IndexFileCount.Returns(255);
        store.Read(255, 16).Returns(_ => new MemoryStream([1]));
        containerDecoder.Decode(Arg.Any<MemoryStream>())
            .Returns(_ => new Container(new MemoryStream(encodedTables[Interlocked.Increment(ref decodeCount) - 1])));

        var provider = new ReferenceTableProvider(store, containerDecoder, codec);

        var first = provider.ReadReferenceTable(16);
        var second = provider.ReadReferenceTable(16);

        Assert.NotSame(first, second);
        Assert.Equal(1, first.Version);
        Assert.Equal(2, second.Version);
        Assert.NotNull(first.GetEntry(1));
        Assert.NotNull(second.GetEntry(2));
        Assert.Equal(21, first.GetEntry(1, 1)!.Id);
        Assert.Equal(22, second.GetEntry(2, 2)!.Id);
        Assert.Equal(2, decodeCount);
        store.Received(2).Read(255, 16);
    }

    [Fact]
    public void ReadReferenceTable_DisposesStoreStreamAndDecodedContainer()
    {
        var fileBuffer = new MemoryStreamSpy();
        fileBuffer.WriteByte(1);
        fileBuffer.Position = 0;
        using var containerData = new MemoryStream(EncodeTable(new ReferenceTableCodec(), 7));
        var container = Substitute.For<IContainer>();
        container.Data.Returns(containerData);
        var store = Substitute.For<IFileStore>();
        store.IndexFileCount.Returns(255);
        store.Read(255, 16).Returns(fileBuffer);
        var containerDecoder = Substitute.For<IContainerDecoder>();
        containerDecoder.Decode(fileBuffer).Returns(container);

        var provider = new ReferenceTableProvider(store, containerDecoder, new ReferenceTableCodec());

        var result = provider.ReadReferenceTable(16);

        Assert.Equal(7, result.Version);
        Assert.True(fileBuffer.IsDisposed);
        container.Received(1).Dispose();
    }

    [Fact]
    public void ReadReferenceTable_PropagatesCorruptDataAndDisposesTemporaryResources()
    {
        var fileBuffer = new MemoryStreamSpy();
        fileBuffer.WriteByte(1);
        fileBuffer.Position = 0;
        using var containerData = new MemoryStream([1]);
        var container = Substitute.For<IContainer>();
        container.Data.Returns(containerData);
        var store = Substitute.For<IFileStore>();
        store.IndexFileCount.Returns(255);
        store.Read(255, 16).Returns(fileBuffer);
        var containerDecoder = Substitute.For<IContainerDecoder>();
        containerDecoder.Decode(fileBuffer).Returns(container);
        var failure = new InvalidDataException("corrupt reference table");
        var codec = Substitute.For<IReferenceTableCodec>();
        codec.Decode(containerData, true).Returns(_ => throw failure);
        var provider = new ReferenceTableProvider(store, containerDecoder, codec);

        var actual = Assert.Throws<InvalidDataException>(() => provider.ReadReferenceTable(16));

        Assert.Same(failure, actual);
        Assert.True(fileBuffer.IsDisposed);
        container.Received(1).Dispose();
    }

    [Fact]
    public void ReadReferenceTable_PreservesInvalidAndReservedIndexFailures()
    {
        var store = Substitute.For<IFileStore>();
        store.IndexFileCount.Returns(256);
        var provider = new ReferenceTableProvider(
            store,
            Substitute.For<IContainerDecoder>(),
            Substitute.For<IReferenceTableCodec>());

        Assert.Throws<IndexOutOfRangeException>(() => provider.ReadReferenceTable(-1));
        Assert.Throws<FileNotFoundException>(() => provider.ReadReferenceTable(256));
        Assert.Throws<IOException>(() => provider.ReadReferenceTable(255));
        store.DidNotReceive().Read(Arg.Any<int>(), Arg.Any<int>());
    }

    private static byte[] EncodeTable(ReferenceTableCodec codec, int version)
    {
        var table = new ReferenceTable(7, version, ReferenceTableFlags.Identifiers, 1);
        var entry = new ReferenceTableEntry(version);
        entry.InitializeEntries(1);
        entry.AddEntry(version, new ReferenceTableChildEntry(0) { Id = version + 20 });
        table.AddEntry(version, entry);
        using var encoded = codec.Encode(table);
        return encoded.ToArray();
    }
}
