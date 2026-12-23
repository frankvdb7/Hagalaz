using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Abstractions.Model;
using NSubstitute;
using Xunit;

namespace Hagalaz.Cache.Tests;

public sealed class ReferenceTableCacheTests
{
    [Fact]
    public void Get_MemoizesPerIndexAndClearOnlyClearsTheRequestedTable()
    {
        var firstTable = Substitute.For<IReferenceTable>();
        var refreshedTable = Substitute.For<IReferenceTable>();
        var unrelatedTable = Substitute.For<IReferenceTable>();
        var provider = Substitute.For<IReferenceTableProvider>();
        provider.ReadReferenceTable(0).Returns(firstTable, refreshedTable);
        provider.ReadReferenceTable(1).Returns(unrelatedTable);
        var cache = new ReferenceTableCache(provider, 3);

        Assert.Same(firstTable, cache.Get(0));
        Assert.Same(firstTable, cache.Get(0));
        Assert.Same(unrelatedTable, cache.Get(1));

        cache.Clear(0);
        cache.Clear(255);
        cache.Clear(3);

        Assert.Same(refreshedTable, cache.Get(0));
        Assert.Same(unrelatedTable, cache.Get(1));
        provider.Received(2).ReadReferenceTable(0);
        provider.Received(1).ReadReferenceTable(1);
    }

    [Fact]
    public void Get_PreservesInvalidIndexFailures()
    {
        var provider = Substitute.For<IReferenceTableProvider>();
        var cache = new ReferenceTableCache(provider, 3);

        Assert.Throws<IndexOutOfRangeException>(() => cache.Get(-1));
        Assert.Throws<FileNotFoundException>(() => cache.Get(3));
        provider.DidNotReceive().ReadReferenceTable(Arg.Any<int>());
    }
}
