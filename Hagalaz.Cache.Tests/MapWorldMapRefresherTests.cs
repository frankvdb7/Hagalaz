using Hagalaz.Cache.Maps;
using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Model;
using Hagalaz.Cache.Logic.Codecs;
using Hagalaz.Cache.Models;
using Hagalaz.Cache.Types;
using Hagalaz.Cache.Types.Providers;
using NSubstitute;
using Xunit;

namespace Hagalaz.Cache.Tests;

public sealed class MapWorldMapRefresherTests
{
    private const int MainFile = 1;
    private const int DetailsFile = 2;
    private const int West = 32 << 8 | 39;
    private const int East = 33 << 8 | 39;

    // One main-map part whose display and real coordinates are 2048,2496 to 2367,2815 (regions 32-36, 39-43).
    private static readonly byte[] Details = [.. "main"u8, 0, .. "Main map"u8, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 100, 0, 1,
        0, 8, 0, 9, 192, 9, 63, 10, 255, 8, 0, 9, 192, 9, 63, 10, 255];

    [Fact]
    public void Refresh_KeepsARefreshOfAnotherRegionThatLandsWhileThisOneIsGenerating()
    {
        using var map = new FakeMaps();
        var refresher = new MapWorldMapRefresher(map.Cache, new RegionMapArchive(map.Cache), _ => null);
        var interleaved = false;
        map.SetRegion(West, 10, underlay: 4);
        map.SetRegion(East, 11, underlay: 6);
        // The east refresh is written after the west one read `main` but before it rewrites it.
        map.BeforeReplace = () =>
        {
            if (interleaved) return;
            interleaved = true;
            Assert.Equal([East], refresher.Refresh([East]).Refreshed);
        };

        Assert.Equal([West], refresher.Refresh([West]).Refreshed);

        var area = WorldMapAreaCodec.Read(map.Main);
        Assert.Equal(4, Underlay(map.Main, area, 0));
        Assert.Equal(6, Underlay(map.Main, area, 1));
    }

    [Fact]
    public void Refresh_RegeneratesARegionSavedAndRefreshedWhileThisRefreshWasGenerating()
    {
        using var map = new FakeMaps();
        var refresher = new MapWorldMapRefresher(map.Cache, new RegionMapArchive(map.Cache), _ => null);
        var interleaved = false;
        map.SetRegion(West, 10, underlay: 4);
        // A save of the west terrain and its own refresh both land after this refresh generated the old tiles.
        map.BeforeReplace = () =>
        {
            if (interleaved) return;
            interleaved = true;
            map.SetRegion(West, 10, underlay: 5);
            Assert.Equal([West], refresher.Refresh([West]).Refreshed);
        };

        // The save's own refresh already wrote the new tiles, so this one finds them in place.
        Assert.Equal([West], refresher.Refresh([West]).Unchanged);

        Assert.Equal(5, Underlay(map.Main, WorldMapAreaCodec.Read(map.Main), 0));
    }

    [Fact]
    public void Refresh_SkipsARegionInsideTheMapPartWithoutReadingItsFilesWhenMainHasNoBlockForIt()
    {
        using var map = new FakeMaps { Main = Area((32, 39)) };
        map.SetRegion(East, 11, underlay: 6);

        var result = new MapWorldMapRefresher(map.Cache, new RegionMapArchive(map.Cache), _ => null).Refresh([East]);

        Assert.Equal([new MapWorldMapSkip(East, "Region is not on the main world map.")], result.Skipped);
        map.Cache.DidNotReceive().ReadContainer(5, 11);
    }

    private static int Underlay(byte[] main, WorldMapAreaFile area, int block) =>
        WorldMapAreaCodec.DecodeRegion(main, area, area.Blocks[block])[0].Layers[0].Underlay;

    /// <summary>A strict cache holding the main world map and the region files written to it.</summary>
    private sealed class FakeMaps : IDisposable
    {
        private readonly Dictionary<string, (int File, int Version)> _files = new();
        private readonly Dictionary<string, int> _regionFileIds = new();
        private readonly Dictionary<int, byte[]> _regionTerrain = new();

        public FakeMaps()
        {
            Cache.GetFileId(23, "main").Returns(MainFile);
            Cache.GetFileId(23, "details").Returns(DetailsFile);
            Cache.ReadArchive(23, DetailsFile).Returns(_ =>
            {
                var archive = new Archive(1);
                archive.Entries![0] = new MemoryStream(Details);
                return archive;
            });
            Cache.ReadReferenceTable(5).Returns(_ => Table());
            Cache.ReadContainer(23, MainFile).Returns(_ => new Container(CompressionType.Gzip, new MemoryStream(Main)));
            Cache.TryReplaceContainer(23, MainFile, Arg.Any<byte[]>(), Arg.Any<IContainer>())
                .Returns(callInfo =>
                {
                    BeforeReplace();
                    var expected = callInfo.ArgAt<byte[]>(2);
                    var replacement = callInfo.ArgAt<IContainer>(3);
                    if (!expected.AsSpan().SequenceEqual(Main)) return false;
                    Main = replacement.Data.ToArray();
                    return true;
                });
        }

        public ICacheAPI Cache { get; } = Substitute.For<ICacheAPI>();
        public byte[] Main { get; set; } = Area((32, 39), (33, 39));
        public Action BeforeReplace { get; set; } = () => { };

        /// <summary>Stores a region's terrain, bumping its version the way a cache write does.</summary>
        public void SetRegion(int region, int terrainFile, int underlay)
        {
            var (x, y) = (region >> 8, region & 255);
            var name = $"m{x}_{y}";
            var terrain = MapTerrainPatcher.Patch(new byte[4 * 64 * 64], [new MapTerrainTileChange(0, 0, 0, Underlay: underlay)]);
            _files[name] = (terrainFile, _files.GetValueOrDefault(name).Version + 1);
            _regionFileIds[name] = terrainFile;
            _regionFileIds[$"l{x}_{y}"] = -1;
            _regionTerrain[terrainFile] = terrain;
            Cache.GetFileId(5, name).Returns(terrainFile);
            Cache.GetFileId(5, $"l{x}_{y}").Returns(-1);
            Cache.ReadContainer(5, terrainFile).Returns(_ => new Container(new MemoryStream(_regionTerrain[terrainFile])));
        }

        public void Dispose()
        {
            foreach (var call in Cache.ReceivedCalls())
            {
                var name = call.GetMethodInfo().Name;
                var args = call.GetArguments();
                var allowed = (name, args.Length) switch
                {
                    (nameof(ICacheAPI.GetFileId), 2) => (args[0], args[1]) is (23, "main" or "details")
                        || (args[0] is 5 && args[1] is string fileName && _regionFileIds.ContainsKey(fileName)),
                    (nameof(ICacheAPI.ReadArchive), 2) => args[0] is 23 && args[1] is DetailsFile,
                    (nameof(ICacheAPI.ReadReferenceTable), 1) => args[0] is 5,
                    (nameof(ICacheAPI.ReadContainer), 2) => (args[0] is 23 && args[1] is MainFile)
                        || (args[0] is 5 && args[1] is int file && _regionTerrain.ContainsKey(file)),
                    (nameof(ICacheAPI.TryReplaceContainer), 4) => args[0] is 23 && args[1] is MainFile,
                    _ => false
                };
                Assert.True(allowed, $"Unexpected ICacheAPI call: {name}({string.Join(", ", args)})");
            }
        }

        private IReferenceTable Table()
        {
            var versions = _files.Values.ToDictionary(file => file.File, file => file.Version);
            var table = Substitute.For<IReferenceTable>();
            table.GetFileId(Arg.Any<string>()).Returns(callInfo =>
                _files.TryGetValue(callInfo.Arg<string>()!, out var file) ? file.File : -1);
            table.GetEntry(Arg.Any<int>()).Returns(callInfo =>
            {
                if (!versions.TryGetValue(callInfo.Arg<int>(), out var version))
                {
                    return null;
                }

                var entry = Substitute.For<IReferenceTableEntry>();
                entry.Version.Returns(version);
                return entry;
            });
            return table;
        }
    }

    private static byte[] Area(params (int X, int Y)[] blocks)
    {
        using var stream = new MemoryStream();
        stream.Write([2, 7, 9, 1, 40]);
        foreach (var (x, y) in blocks)
        {
            stream.Write([0, (byte)x, (byte)y]);
            stream.Write(Enumerable.Repeat((byte)(62 << 2), 4096).ToArray());
        }
        return stream.ToArray();
    }
}
