using Hagalaz.Cache.Maps;
using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Types.Factories;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;
using Hagalaz.Cache.Extensions;
using Hagalaz.Cache.Abstractions.Types.Providers;
using Hagalaz.Cache.Models;
using Hagalaz.Cache.Types.Providers;

namespace Hagalaz.Cache.Tests
{
    public class MapProviderTests
    {
        private readonly ICacheAPI _cacheApi;
        private readonly IMapCodec _codec;
        private readonly MapTypeFactory _typeFactory;
        private readonly ILogger<MapProvider> _logger;
        private readonly MapProvider _provider;

        public MapProviderTests()
        {
            _cacheApi = Substitute.For<ICacheAPI>();
            _codec = Substitute.For<IMapCodec>();
            _typeFactory = new MapTypeFactory();
            _logger = Substitute.For<ILogger<MapProvider>>();
            _provider = new MapProvider(_cacheApi, new RegionMapArchive(_cacheApi), _codec, _typeFactory, _logger);
        }

        [Fact]
        public void Get_WithXteaKeys_PassesKeysToCacheApi()
        {
            // Arrange
            var xteaKeys = new[] { 1, 2, 3, 4 };
            _cacheApi.GetFileId(5, "m0_123").Returns(-1);
            _cacheApi.GetFileId(5, "l0_123").Returns(1);
            var container = new Container(new MemoryStream());
            _cacheApi.ReadContainer(5, 1, xteaKeys).Returns(container);

            // Act
            _provider.Get(123, xteaKeys);

            // Assert
            _cacheApi.Received(1).ReadContainer(5, 1, xteaKeys);
        }

        [Fact]
        public void Get_DisposesInputContainersAndCombinedStreamAfterDecode()
        {
            var terrainData = new MemoryStream(new byte[] { 81, 0, 0, 0, 0 });
            var objectData = new MemoryStream(new byte[] { 0x80, 0x00 });
            var terrainContainer = new Container(terrainData);
            var objectContainer = new Container(objectData);
            MemoryStream combinedStream = null!;
            var decodedMap = _typeFactory.CreateType(123);

            _cacheApi.GetFileId(5, "m0_123").Returns(1);
            _cacheApi.ReadContainer(5, 1).Returns(terrainContainer);
            _cacheApi.GetFileId(5, "l0_123").Returns(2);
            _cacheApi.ReadContainer(5, 2).Returns(objectContainer);
            _codec.Decode(123, Arg.Any<MemoryStream>())
                .Returns(callInfo =>
                {
                    combinedStream = callInfo.Arg<MemoryStream>()!;
                    Assert.True(combinedStream.CanRead);
                    return decodedMap;
                });

            var actual = _provider.Get(123);

            Assert.Same(decodedMap, actual);
            Assert.Throws<ObjectDisposedException>(() => _ = terrainData.Length);
            Assert.Throws<ObjectDisposedException>(() => _ = objectData.Length);
            Assert.Throws<ObjectDisposedException>(() => _ = combinedStream.Length);
        }

        [Fact]
        public void Get_WithoutXteaKeys_ReadsObjectDataWithoutDecryption()
        {
            _cacheApi.GetFileId(5, "m0_123").Returns(-1);
            _cacheApi.GetFileId(5, "l0_123").Returns(1);
            _cacheApi.ReadContainer(5, 1).Returns(new Container(new MemoryStream()));

            _provider.Get(123);

            _cacheApi.Received(1).ReadContainer(5, 1);
            _cacheApi.DidNotReceive().ReadContainer(5, 1, Arg.Any<int[]>());
        }

        [Fact]
        public void Get_WithEmptyXteaKeys_ReadsObjectDataWithoutDecryption()
        {
            _cacheApi.GetFileId(5, "m0_123").Returns(-1);
            _cacheApi.GetFileId(5, "l0_123").Returns(1);
            _cacheApi.ReadContainer(5, 1).Returns(new Container(new MemoryStream()));

            _provider.Get(123, Array.Empty<int>());

            _cacheApi.Received(1).ReadContainer(5, 1);
            _cacheApi.DidNotReceive().ReadContainer(5, 1, Arg.Any<int[]>());
        }

        [Fact]
        public void DecodedMapRegion_ConstructorSnapshotsItsInputs()
        {
            var adjusted = new List<Hagalaz.Cache.Abstractions.Types.IMapObject> { new Hagalaz.Cache.Types.MapObject { Id = 1 } };
            var region = new DecodedMapRegion(adjusted, [], [], new sbyte[4, 64, 64]);

            adjusted.Clear();

            Assert.Single(region.ObjectPlacements);
        }

        [Fact]
        public void DecodedMapRegion_DerivesTheAdjustedViewOnceFromItsOwnedSnapshots()
        {
            var raw = new List<Hagalaz.Cache.Abstractions.Types.IMapObject> { new Hagalaz.Cache.Types.MapObject { Id = 1 } };
            var terrain = new sbyte[4, 64, 64];
            var derivations = 0;
            var region = DecodedMapRegion.CreateWithDerivedObjectPlacements(raw, [], terrain, (owned, _) =>
            {
                derivations++;
                return owned;
            });

            raw.Clear();
            Assert.Equal(0, derivations);
            Assert.Single(region.ObjectPlacements);
            Assert.Single(region.ObjectPlacements);
            Assert.Equal(1, derivations);
            Assert.Single(region.RawObjectPlacements);
        }

        [Fact]
        public void DecodeRegion_WhenMapArchivesAreAbsent_UsesEmptyMapData()
        {
            _cacheApi.GetFileId(5, Arg.Any<string>()).Returns(-1);

            var decodedRegion = _provider.DecodeRegion(257, Array.Empty<int>(), CancellationToken.None);

            Assert.Empty(decodedRegion.ObjectPlacements);
            Assert.Empty(decodedRegion.BlockedTiles);
            _cacheApi.DidNotReceive().ReadContainer(Arg.Any<int>(), Arg.Any<int>());
            _cacheApi.DidNotReceive().ReadContainer(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int[]>());
        }

        [Fact]
        public void DecodeRegion_WhenCancellationIsRequested_DoesNotReadMapArchives()
        {
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            Assert.Throws<OperationCanceledException>(() => _provider.DecodeRegion(
                257,
                Array.Empty<int>(),
                cancellation.Token));

            _cacheApi.DidNotReceive().GetFileId(Arg.Any<int>(), Arg.Any<string>());
        }

        [Fact]
        public void DecodeRegion_WhenTerrainContainerCannotBeRead_PropagatesTheFailure()
        {
            AssertDecodeRegionPropagatesContainerFailure(terrainFileId: 1, objectFileId: -1);
        }

        [Fact]
        public void DecodeRegion_WhenObjectContainerCannotBeRead_PropagatesTheFailure()
        {
            AssertDecodeRegionPropagatesContainerFailure(terrainFileId: -1, objectFileId: 2);
        }

        [Fact]
        public void DecodeRegion_ReportsFullCoordinatesAcrossChunksAndPlanes()
        {
            // Arrange
            var terrainData = new MemoryStream(new byte[] { 0 });
            var objectData = CreateObjectData(
                (1, 24, 40, 0, 10, 2),
                (2, 9, 10, 2, 2, 3));

            SetupRegionContainers(terrainData, objectData);

            // Act
            var decodedRegion = _provider.DecodeRegion(257, Array.Empty<int>(), CancellationToken.None);

            // Assert
            Assert.Collection(decodedRegion.ObjectPlacements,
                obj => Assert.Equal((1, 10, 2, 24, 40, 0), (obj.Id, obj.ShapeType, obj.Rotation, obj.X, obj.Y, obj.Z)),
                obj => Assert.Equal((2, 2, 3, 9, 10, 2), (obj.Id, obj.ShapeType, obj.Rotation, obj.X, obj.Y, obj.Z)));
            Assert.Empty(decodedRegion.BlockedTiles);
            Assert.Throws<ObjectDisposedException>(() => _ = terrainData.Length);
            Assert.Throws<ObjectDisposedException>(() => _ = objectData.Length);
        }

        [Fact]
        public void DecodeRegion_ReportsGroundFlagsOnEveryPlane()
        {
            // Arrange
            var terrainData = CreateTerrainData((0, 7, 8), (3, 9, 10));
            var objectData = new MemoryStream();

            SetupRegionContainers(terrainData, objectData);

            // Act
            var decodedRegion = _provider.DecodeRegion(257, Array.Empty<int>(), CancellationToken.None);

            // Assert
            Assert.Equal([(7, 8, 0), (9, 10, 3)], decodedRegion.BlockedTiles.Select(tile => (tile.LocalX, tile.LocalY, tile.Z)));
            Assert.Empty(decodedRegion.ObjectPlacements);
        }

        private void SetupRegionContainers(MemoryStream terrainData, MemoryStream objectData)
        {
            _cacheApi.GetFileId(5, "m1_1").Returns(1);
            _cacheApi.ReadContainer(5, 1).Returns(new Container(terrainData));
            _cacheApi.GetFileId(5, "l1_1").Returns(2);
            _cacheApi.ReadContainer(5, 2).Returns(new Container(objectData));
        }

        private static MemoryStream CreateObjectData(params (int Id, int X, int Y, int Z, int ShapeType, int Rotation)[] placements)
        {
            var stream = new MemoryStream();
            var previousId = -1;
            foreach (var group in placements.GroupBy(placement => placement.Id).OrderBy(group => group.Key))
            {
                stream.WriteHugeSmart(group.Key - previousId);
                previousId = group.Key;

                var previousLocation = 0;
                foreach (var placement in group.OrderBy(placement => (placement.Z << 12) | (placement.X << 6) | placement.Y))
                {
                    var location = (placement.Z << 12) | (placement.X << 6) | placement.Y;
                    stream.WriteSmart(location - previousLocation + 1);
                    previousLocation = location;
                    stream.WriteByte((placement.ShapeType << 2) | placement.Rotation);
                }

                stream.WriteSmart(0);
            }

            stream.WriteHugeSmart(0);
            stream.Position = 0;
            return stream;
        }

        private static MemoryStream CreateTerrainData(params (int Z, int X, int Y)[] flaggedTiles)
        {
            var flagged = flaggedTiles.ToHashSet();
            var stream = new MemoryStream();
            for (var z = 0; z < 4; z++)
                for (var x = 0; x < 64; x++)
                    for (var y = 0; y < 64; y++)
                    {
                        if (flagged.Contains((z, x, y)))
                        {
                            stream.WriteByte(50);
                        }

                        stream.WriteByte(0);
                    }

            stream.Position = 0;
            return stream;
        }

        private void AssertDecodeRegionPropagatesContainerFailure(int terrainFileId, int objectFileId)
        {
            var failure = new InvalidDataException("invalid map container");
            _cacheApi.GetFileId(5, "m1_1").Returns(terrainFileId);
            _cacheApi.GetFileId(5, "l1_1").Returns(objectFileId);
            var fileId = terrainFileId >= 0 ? terrainFileId : objectFileId;
            _cacheApi.ReadContainer(5, fileId).Returns(_ => throw failure);

            var actual = Assert.Throws<InvalidDataException>(() => _provider.DecodeRegion(
                257,
                Array.Empty<int>(),
                CancellationToken.None));

            Assert.Same(failure, actual);
        }
    }
}
