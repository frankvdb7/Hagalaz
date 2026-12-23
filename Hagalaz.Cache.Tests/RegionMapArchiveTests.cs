using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Model;
using Hagalaz.Cache.Logic.Codecs;
using Hagalaz.Cache.Maps;
using Hagalaz.Cache.Models;
using Hagalaz.Cache.Types;
using NSubstitute;
using Xunit;

namespace Hagalaz.Cache.Tests;

public sealed class RegionMapArchiveTests
{
    private const int Region = 12850;
    private static readonly byte[] StoredTerrain = Fixture("terrain-12850.dat");
    private static readonly byte[] StoredLandscape = Fixture("landscape-12850.dat");

    [Theory]
    [InlineData(RegionMapFile.Terrain, "m50_50")]
    [InlineData(RegionMapFile.Landscape, "l50_50")]
    [InlineData(RegionMapFile.UnderwaterTerrain, "um50_50")]
    [InlineData(RegionMapFile.UnderwaterLandscape, "ul50_50")]
    public void Locate_FindsEachKindByItsStoredName(RegionMapFile kind, string name)
    {
        using var index = new FakeIndex();
        index.Store(name, [1]);

        Assert.Equal(index.FileOf(name), new RegionMapArchive(index.Cache).Locate(Region, kind));
        Assert.Null(new RegionMapArchive(index.Cache).Locate(Region + 1, kind));
    }

    [Fact]
    public void ListRegions_ListsRegionsWithTerrainOrLandscapeFromOneTableRead()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", [1]);
        index.Store("l50_50", [1]);
        index.Store("m50_51", [1]);
        index.Store("um50_52", [1]);
        index.Store("n50_53", [1]);

        var regions = new RegionMapArchive(index.Cache).ListRegions().Value;

        Assert.Equal(
            [new RegionMapEntry(Region, 50, 50, index.FileOf("m50_50"), index.FileOf("l50_50")), new RegionMapEntry(Region + 1, 50, 51, index.FileOf("m50_51"), null)],
            regions);
        Assert.Equal(1, index.TableReads);
    }

    [Fact]
    public void ListRegions_FailsWithoutNamedReferenceMetadata()
    {
        using var index = new FakeIndex { Named = false };

        Assert.True(new RegionMapArchive(index.Cache).ListRegions().HasError<RegionMapNamesMissingError>());
        Assert.False(new RegionMapArchive(index.Cache).HasNamedFiles);
    }

    [Fact]
    public void Revisions_ReadsTheVersionsOfSeveralRegionsFromOneTableRead()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", [1]);
        index.Store("m50_50", [2]);
        index.Store("l50_50", [1]);
        index.Store("m50_51", [1]);

        var revisions = new RegionMapArchive(index.Cache).Revisions([Region, Region + 1, Region + 2]);

        Assert.Equal(new RegionMapRevision(1, 0), revisions[Region]);
        Assert.Equal(new RegionMapRevision(0, -1), revisions[Region + 1]);
        Assert.Equal(new RegionMapRevision(-1, -1), revisions[Region + 2]);
        Assert.Equal(1, index.TableReads);
    }

    [Fact]
    public void ReadTerrain_DecodesTheTilesAndTrailer()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", StoredTerrain);

        var terrain = new RegionMapArchive(index.Cache).ReadTerrain(Region).Value;

        Assert.Equal(DecodeTerrain(StoredTerrain)[0].Underlays, terrain.Planes[0].Underlays);
        Assert.NotNull(terrain.Atmosphere);
        Assert.False(terrain.TrailerTruncated);
    }

    [Fact]
    public void ReadTerrain_ReportsATruncatedTrailerAsTerrainWithDefaultLighting()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", [.. new byte[4 * 64 * 64], 0, 1]);

        var terrain = new RegionMapArchive(index.Cache).ReadTerrain(Region).Value;

        Assert.True(terrain.TrailerTruncated);
        Assert.Null(terrain.Atmosphere);
    }

    [Fact]
    public void Reads_ReportAbsentAndUnreadableFilesWithTheirRegionAndKind()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", [51]);
        var archive = new RegionMapArchive(index.Cache);

        var unreadable = Assert.Single(archive.ReadTerrain(Region).Errors.OfType<RegionMapFileUnreadableError>());
        var absent = Assert.Single(archive.ReadLandscape(Region).Errors.OfType<RegionMapFileAbsentError>());

        Assert.Equal((Region, RegionMapFile.Terrain), (unreadable.Region, unreadable.Kind));
        Assert.IsType<EndOfStreamException>(unreadable.Cause);
        Assert.Equal((Region, RegionMapFile.Landscape), (absent.Region, absent.Kind));
    }

    [Fact]
    public void ReadLandscape_TreatsAPlacementOutsideTheSourcePlanesAsUnreadable()
    {
        using var index = new FakeIndex();
        // Object 0 at location (plane 4, 0, 0): the location step is (4 << 12) + 1 as a two-byte smart.
        index.Store("l50_50", [0x01, 0xC0, 0x01, 0x00, 0x00, 0x00]);

        var error = Assert.Single(new RegionMapArchive(index.Cache).ReadLandscape(Region).Errors.OfType<RegionMapFileUnreadableError>());

        Assert.IsType<InvalidDataException>(error.Cause);
    }

    [Fact]
    public void ReadUnderwaterLandscape_PropagatesCancellation()
    {
        using var index = new FakeIndex();
        index.Store("ul50_50", StoredLandscape);

        Assert.Throws<OperationCanceledException>(() => new RegionMapArchive(index.Cache).ReadUnderwaterLandscape(Region, new CancellationToken(true)));
    }

    [Fact]
    public void ApplyTerrain_WritesTheChangeAndReportsItVerified()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", StoredTerrain);

        Assert.True(new RegionMapArchive(index.Cache).ApplyTerrain(Region, [new MapTerrainTileChange(0, 10, 20, Underlay: 3)], 0).IsSuccess);

        var planes = DecodeTerrain(index.Read("m50_50"));
        Assert.Equal(3, planes[0].Underlays[10 * 64 + 20]);
        Assert.Equal(CompressionType.Gzip, index.CompressionOf("m50_50"));
        index.Cache.DidNotReceive().Write(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IContainer>());
    }

    [Fact]
    public void ApplyTerrain_RefusesAFileWrittenSinceItWasLoaded()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", StoredTerrain);
        index.Store("m50_50", StoredTerrain);

        var result = new RegionMapArchive(index.Cache).ApplyTerrain(Region, [new MapTerrainTileChange(0, 10, 20, Underlay: 3)], 0);

        var conflict = Assert.Single(result.Errors.OfType<RegionMapFileConflictError>());
        Assert.Equal((Region, RegionMapFile.Terrain, 0, 1), (conflict.Region, conflict.Kind, conflict.ExpectedVersion, conflict.CurrentVersion));
        Assert.Equal(0, index.Replacements);
    }

    [Fact]
    public void ApplyTerrain_RefusesWhenAnotherChangeLandsBeforeTheWrite()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", StoredTerrain);
        var archive = new RegionMapArchive(index.Cache);
        index.BeforeReplace = () =>
        {
            // Another tile change is written after this one read the file but before it writes.
            index.BeforeReplace = () => { };
            Assert.True(archive.ApplyTerrain(Region, [new MapTerrainTileChange(0, 30, 40, Underlay: 5)], 0).IsSuccess);
        };

        Assert.True(archive.ApplyTerrain(Region, [new MapTerrainTileChange(0, 10, 20, Underlay: 3)], 0).HasError<RegionMapFileConflictError>());

        var planes = DecodeTerrain(index.Read("m50_50"));
        Assert.Equal(5, planes[0].Underlays[30 * 64 + 40]);
        Assert.NotEqual(3, planes[0].Underlays[10 * 64 + 20]);
        Assert.Equal(1, index.Replacements);
    }

    [Fact]
    public void ApplyTerrain_ReportsAWriteThatReopensDifferentlyAsUnverified()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", StoredTerrain);
        index.AfterReplace = () => index.Store("m50_50", StoredTerrain);

        var result = new RegionMapArchive(index.Cache).ApplyTerrain(Region, [new MapTerrainTileChange(0, 10, 20, Underlay: 3)], 0);

        Assert.True(result.HasError<RegionMapWriteUnverifiedError>());
    }

    [Fact]
    public void ApplyTerrain_ReportsUnreadableTerrainWithoutWriting()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", [51]);

        var result = new RegionMapArchive(index.Cache).ApplyTerrain(Region, [new MapTerrainTileChange(0, 0, 0, Underlay: 3)], 0);

        Assert.True(result.HasError<RegionMapFileUnreadableError>());
        Assert.Equal(0, index.Replacements);
    }

    [Fact]
    public void ApplyTerrain_WritesNothingWhenTheTilesAlreadyHoldTheChange()
    {
        using var index = new FakeIndex();
        index.Store("m50_50", StoredTerrain);
        var underlay = DecodeTerrain(StoredTerrain)[0].Underlays[10 * 64 + 20];

        Assert.True(new RegionMapArchive(index.Cache).ApplyTerrain(Region, [new MapTerrainTileChange(0, 10, 20, Underlay: underlay)], 0).IsSuccess);

        Assert.Equal(0, index.Replacements);
    }

    [Fact]
    public void ApplyTerrain_ReportsAnAbsentTerrain()
    {
        using var index = new FakeIndex();

        Assert.True(new RegionMapArchive(index.Cache).ApplyTerrain(Region, [], 0).HasError<RegionMapFileAbsentError>());
    }

    [Fact]
    public void ReplaceLandscape_WritesPlacementsKeepingTheStoredCompression()
    {
        using var index = new FakeIndex();
        index.Store("l50_50", StoredLandscape, CompressionType.Bzip2);
        MapRenderPlacement[] mine = [new(1, 10, 0, 1, 1, 0)];

        Assert.True(new RegionMapArchive(index.Cache).ReplaceLandscape(Region, mine, 0).IsSuccess);

        Assert.Equal(mine, DecodeLandscape(index.Read("l50_50")));
        Assert.Equal(CompressionType.Bzip2, index.CompressionOf("l50_50"));
        index.Cache.DidNotReceive().Write(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IContainer>());
    }

    private static readonly int[] Keys = [11, 22, 33, 44];

    [Fact]
    public void ReplaceLandscape_WithKeysReadsAndWritesTheProtectedFileWithThem()
    {
        using var index = new FakeIndex { ProtectedWith = Keys };
        index.Store("l50_50", StoredLandscape, CompressionType.Bzip2);
        MapRenderPlacement[] mine = [new(1, 10, 0, 1, 1, 0)];

        Assert.True(new RegionMapArchive(index.Cache).ReplaceLandscape(Region, mine, 0, Keys).IsSuccess);

        Assert.Equal(mine, DecodeLandscape(index.Read("l50_50")));
        Assert.Equal(1, index.Replacements);
    }

    [Fact]
    public void ReplaceLandscape_WithoutKeysRefusesAProtectedFileWithoutWriting()
    {
        using var index = new FakeIndex { ProtectedWith = Keys, BeforeRead = () => throw new InvalidDataException("Encrypted bytes do not decompress.") };
        index.Store("l50_50", StoredLandscape, CompressionType.Bzip2);

        var result = new RegionMapArchive(index.Cache).ReplaceLandscape(Region, [], 0);

        Assert.True(result.HasError<RegionMapFileUnreadableError>());
        Assert.Equal(0, index.Replacements);
    }

    [Fact]
    public void ReplaceLandscape_WithWrongKeysRefusesWithoutWriting()
    {
        using var index = new FakeIndex { ProtectedWith = Keys };
        index.Store("l50_50", StoredLandscape, CompressionType.Bzip2);
        var before = index.Read("l50_50");

        var result = new RegionMapArchive(index.Cache).ReplaceLandscape(Region, [], 0, [1, 2, 3, 4]);

        Assert.True(result.HasError<RegionMapFileUnreadableError>());
        Assert.Equal(0, index.Replacements);
        Assert.Equal(before, index.Read("l50_50"));
    }

    [Fact]
    public void ReplaceLandscape_WithKeysRefusesAnUncompressedFileThatCannotConfirmThem()
    {
        using var index = new FakeIndex { ProtectedWith = Keys };
        index.Store("l50_50", StoredLandscape, CompressionType.None);

        var result = new RegionMapArchive(index.Cache).ReplaceLandscape(Region, [], 0, Keys);

        Assert.True(result.HasError<RegionMapFileUnreadableError>());
        Assert.Equal(0, index.Replacements);
    }

    [Theory]
    [InlineData(new[] { 0, 0, 0, 0 })]
    [InlineData(new[] { 1, 2, 3 })]
    public void ReplaceLandscape_RejectsUnusableKeysBeforeReading(int[] keys)
    {
        using var index = new FakeIndex();
        index.Store("l50_50", StoredLandscape);

        Assert.Throws<ArgumentException>(() => new RegionMapArchive(index.Cache).ReplaceLandscape(Region, [], 0, keys));
        Assert.Equal(0, index.ContainerReads);
    }

    [Fact]
    public void ReplaceLandscape_RefusesAStaleVersionWithoutOverwritingTheNewerLandscape()
    {
        using var index = new FakeIndex();
        index.Store("l50_50", StoredLandscape);
        var archive = new RegionMapArchive(index.Cache);
        index.BeforeReplace = () =>
        {
            index.BeforeReplace = () => { };
            Assert.True(archive.ReplaceLandscape(Region, [new MapRenderPlacement(2, 10, 0, 2, 2, 0)], 0).IsSuccess);
        };

        var result = archive.ReplaceLandscape(Region, [new MapRenderPlacement(1, 10, 0, 1, 1, 0)], 0);

        Assert.True(result.HasError<RegionMapFileConflictError>());
        Assert.Equal([new MapRenderPlacement(2, 10, 0, 2, 2, 0)], DecodeLandscape(index.Read("l50_50")));
    }

    [Fact]
    public void ReplaceLandscape_RefusesWhenAnotherSaveLandsBetweenTheLoadAndTheRead()
    {
        using var index = new FakeIndex();
        index.Store("l50_50", StoredLandscape);
        var archive = new RegionMapArchive(index.Cache);
        MapRenderPlacement[] newer = [new(2, 10, 0, 2, 2, 0)];
        index.BeforeRead = () =>
        {
            index.BeforeRead = () => { };
            Assert.True(archive.ReplaceLandscape(Region, newer, 0).IsSuccess);
        };

        var result = archive.ReplaceLandscape(Region, [new MapRenderPlacement(1, 10, 0, 1, 1, 0)], 0);

        Assert.True(result.HasError<RegionMapFileConflictError>());
        Assert.Equal(newer, DecodeLandscape(index.Read("l50_50")));
    }

    [Fact]
    public void ReplaceLandscape_ReportsAWriteThatReopensUnreadableAsUnverified()
    {
        using var index = new FakeIndex();
        index.Store("l50_50", StoredLandscape);
        index.AfterReplace = () => index.Store("l50_50", [0x80]);

        var result = new RegionMapArchive(index.Cache).ReplaceLandscape(Region, [new MapRenderPlacement(1, 10, 0, 1, 1, 0)], 0);

        Assert.True(result.HasError<RegionMapWriteUnverifiedError>());
    }

    [Fact]
    public void ReplaceLandscape_RefusesALandscapeReplacedByAnUnreadableOneBeforeTheWrite()
    {
        using var index = new FakeIndex();
        index.Store("l50_50", StoredLandscape);
        index.BeforeReplace = () =>
        {
            index.BeforeReplace = () => { };
            index.Store("l50_50", [0x80]);
        };

        var result = new RegionMapArchive(index.Cache).ReplaceLandscape(Region, [], 0);

        Assert.True(result.HasError<RegionMapFileConflictError>());
        Assert.Equal([0x80], index.Read("l50_50"));
    }

    [Fact]
    public void ReplaceLandscape_WritesNothingWhenThePlacementsAreTheStoredOnes()
    {
        using var index = new FakeIndex();
        index.Store("l50_50", StoredLandscape);

        var result = new RegionMapArchive(index.Cache).ReplaceLandscape(Region, DecodeLandscape(StoredLandscape), 0);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, index.Replacements);
    }

    [Fact]
    public void ReplaceLandscape_ReportsAnAbsentLandscape()
    {
        using var index = new FakeIndex();

        Assert.True(new RegionMapArchive(index.Cache).ReplaceLandscape(Region, [], 0).HasError<RegionMapFileAbsentError>());
    }

    private static MapRenderPlacement[] DecodeLandscape(byte[] data)
    {
        using var stream = new MemoryStream(data);
        return MapRenderDecoder.DecodeLandscape(stream);
    }

    private static TerrainRenderPlane[] DecodeTerrain(byte[] data)
    {
        using var stream = new MemoryStream(data);
        return MapRenderDecoder.DecodeTerrain(stream, Region);
    }

    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "maps", name));

    /// <summary>Index 5 in memory: named files whose version rises with every write, and a compare-and-swap like the cache's.</summary>
    private sealed class FakeIndex : IDisposable
    {
        private readonly Dictionary<string, (int File, byte[] Data, CompressionType Compression, int Version)> _files = new();

        public FakeIndex()
        {
            Cache.GetFileId(5, Arg.Any<string>()).Returns(callInfo =>
                _files.TryGetValue(callInfo.Arg<string>()!, out var file) ? file.File : -1);
            Cache.ReadReferenceTable(5).Returns(_ =>
            {
                TableReads++;
                return Table();
            });
            Cache.ReadContainer(5, Arg.Any<int>()).Returns(callInfo =>
            {
                BeforeRead();
                ContainerReads++;
                var file = callInfo.ArgAt<int>(1);
                var stored = _files.Values.Single(entry => entry.File == file);
                return new Container(stored.Compression, new MemoryStream(stored.Data));
            });
            Cache.ReadContainer(5, Arg.Any<int>(), Arg.Any<int[]>()).Returns(callInfo =>
            {
                var file = callInfo.ArgAt<int>(1);
                var keys = callInfo.ArgAt<int[]>(2);
                if (ProtectedWith is null || !keys.SequenceEqual(ProtectedWith)) throw new InvalidDataException("Wrong XTEA keys.");
                var stored = _files.Values.Single(entry => entry.File == file);
                return new Container(stored.Compression, new MemoryStream(stored.Data));
            });
            Cache.TryReplaceContainer(5, Arg.Any<int>(), Arg.Any<byte[]>(), Arg.Any<IContainer>(), Arg.Any<int[]>())
                .Returns(callInfo =>
                {
                    var file = callInfo.ArgAt<int>(1);
                    var expected = callInfo.ArgAt<byte[]>(2);
                    var replacement = callInfo.ArgAt<IContainer>(3);
                    var keys = callInfo.ArgAt<int[]>(4);
                    Assert.Equal(ProtectedWith, keys);
                    var name = _files.Single(entry => entry.Value.File == file).Key;
                    if (!expected.AsSpan().SequenceEqual(_files[name].Data)) return false;
                    Replacements++;
                    Store(name, replacement.Data.ToArray(), replacement.CompressionType);
                    return true;
                });
            Cache.TryReplaceContainer(5, Arg.Any<int>(), Arg.Any<byte[]>(), Arg.Any<IContainer>())
                .Returns(callInfo =>
                {
                    BeforeReplace();
                    var file = callInfo.ArgAt<int>(1);
                    var expected = callInfo.ArgAt<byte[]>(2);
                    var replacement = callInfo.ArgAt<IContainer>(3);
                    var name = _files.Single(entry => entry.Value.File == file).Key;
                    if (!expected.AsSpan().SequenceEqual(_files[name].Data)) return false;
                    Replacements++;
                    Store(name, replacement.Data.ToArray(), replacement.CompressionType);
                    AfterReplace();
                    return true;
                });
        }

        public int[]? ProtectedWith { get; set; }
        public ICacheAPI Cache { get; } = Substitute.For<ICacheAPI>();
        public bool Named { get; init; } = true;
        public Action BeforeReplace { get; set; } = () => { };
        public Action AfterReplace { get; set; } = () => { };
        public Action BeforeRead { get; set; } = () => { };
        public int TableReads { get; private set; }
        public int ContainerReads { get; private set; }
        public int Replacements { get; private set; }

        /// <summary>Stores a file, bumping its version the way a cache write does.</summary>
        public void Store(string name, byte[] data, CompressionType compression = CompressionType.Gzip) =>
            _files[name] = _files.TryGetValue(name, out var stored)
                ? (stored.File, data, compression, stored.Version + 1)
                : (_files.Count + 1, data, compression, 0);

        public int FileOf(string name) => _files[name].File;
        public byte[] Read(string name) => _files[name].Data;
        public CompressionType CompressionOf(string name) => _files[name].Compression;

        public void Dispose()
        {
            foreach (var call in Cache.ReceivedCalls())
            {
                var name = call.GetMethodInfo().Name;
                var args = call.GetArguments();
                Assert.True(
                    name is nameof(ICacheAPI.GetFileId) or nameof(ICacheAPI.ReadReferenceTable) or nameof(ICacheAPI.ReadContainer) or nameof(ICacheAPI.TryReplaceContainer)
                    && args.Length > 0 && args[0] is 5,
                    $"Unexpected ICacheAPI call: {name}({string.Join(", ", args)})");
            }
        }

        private IReferenceTable Table()
        {
            var table = Substitute.For<IReferenceTable>();
            table.Flags.Returns(Named ? ReferenceTableFlags.Identifiers : 0);
            table.Entries.Returns(_ => _files.ToDictionary(
                entry => entry.Value.File,
                entry =>
                {
                    var tableEntry = Substitute.For<IReferenceTableEntry>();
                    tableEntry.Id.Returns(ReferenceTable.CalculateId(entry.Key));
                    tableEntry.Version.Returns(entry.Value.Version);
                    return tableEntry;
                }));
            table.GetFileId(Arg.Any<string>()).Returns(callInfo =>
                _files.TryGetValue(callInfo.Arg<string>()!, out var file) ? file.File : -1);
            table.GetEntry(Arg.Any<int>()).Returns(callInfo =>
            {
                var file = callInfo.Arg<int>();
                return _files.Values.Where(entry => entry.File == file).Select(entry =>
                {
                    var tableEntry = Substitute.For<IReferenceTableEntry>();
                    tableEntry.Version.Returns(entry.Version);
                    return tableEntry;
                }).SingleOrDefault();
            });
            return table;
        }
    }
}
