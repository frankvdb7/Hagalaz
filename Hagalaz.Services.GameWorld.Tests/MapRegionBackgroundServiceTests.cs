using AutoMapper;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Services.GameWorld.Builders;
using Hagalaz.Services.GameWorld.Model.Creatures;
using Hagalaz.Services.GameWorld.Model.Maps.GameObjects;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Store;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class MapRegionBackgroundServiceTests
{
    [TestMethod]
    public async Task ProcessRegionsIfDueAsync_WhenIdleSweepIsNotDueAndNoDimensionsWereVacated_DoesNotEnumerateWorldState()
    {
        var regionService = Substitute.For<IMapRegionService>();
        regionService.FindAllDimensions().Returns([]);
        var service = CreateService(regionService);
        await service.ProcessRegionsIfDueAsync(new Dictionary<int, ICharacter>());

        var character = Substitute.For<ICharacter>();
        await service.ProcessRegionsIfDueAsync(new Dictionary<int, ICharacter> { [42] = character });

        regionService.Received(1).FindAllDimensions();
        _ = character.DidNotReceive().Viewport;
    }

    [TestMethod]
    public async Task ProcessRegionsOnceAsync_DoesNotDestroyRegionWhenExactIdleClaimFails()
    {
        var region = Substitute.For<IMapRegion>();
        const int regionId = 1;
        region.Id.Returns(regionId);
        region.State.Returns(MapRegionState.Ready);
        region.CanDestroy().Returns(true);
        var dimension = Substitute.For<IDimension>();
        dimension.Id.Returns(0);
        var regionService = Substitute.For<IMapRegionService>();
        regionService.FindAllDimensions().Returns(new[] { dimension });
        regionService.FindRegionsByDimension(0).Returns([]);
        regionService.FindIdleRegionsByDimension(0).Returns(new[] { region });
        regionService.TryRemoveIdleMapRegion(regionId, dimension.Id, region).Returns(false);
        var service = CreateService(regionService);

        await service.ProcessRegionsOnceAsync(new Dictionary<int, ICharacter>());

        region.DidNotReceive().Destroy();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task HostedWorker_InvokesDestroyForExactDetachedRegion(bool vacated)
    {
        var region = Substitute.For<IMapRegion>();
        const int regionId = 1;
        region.Id.Returns(regionId);
        region.CanDestroy().Returns(true);
        var destructionStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        region.When(value => value.Destroy()).Do(_ => destructionStarted.TrySetResult());
        var dimension = Substitute.For<IDimension>();
        dimension.Id.Returns(1);
        var detached = false;
        var regionService = Substitute.For<IMapRegionService>();
        regionService.FindAllDimensions().Returns(_ => detached ? [] : new[] { dimension });
        regionService.FindRegionsByDimension(1).Returns([]);
        regionService.FindIdleRegionsByDimension(1).Returns(new[] { region });
        regionService.TryRemoveIdleMapRegion(regionId, dimension.Id, region).Returns(true);
        regionService.TryRemoveIdleDimension(dimension, Arg.Is<IReadOnlyList<IMapRegion>>(idle => idle != null && idle.Count == 1 && ReferenceEquals(idle[0], region)),
            skipIdleDelay: true).Returns(_ =>
        {
            detached = true;
            return true;
        });
        var service = CreateService(regionService);

        await service.StartAsync(CancellationToken.None);
        try
        {
            if (vacated)
                service.ReclaimWhenVacant(dimension);
            await service.ProcessRegionsIfDueAsync(new Dictionary<int, ICharacter>());
            await destructionStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            region.Received(1).Destroy();
            region.DidNotReceive().FindAllNpcs();
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    [TestMethod]
    public async Task HostedWorker_DoesNotRetryFailedDetachedRegion()
    {
        var region = Substitute.For<IMapRegion>();
        region.Id.Returns(1);
        region.CanDestroy().Returns(true);
        var failure = new InvalidOperationException("destructive cleanup failure");
        var destructionFailed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        region.When(value => value.Destroy()).Do(_ =>
        {
            destructionFailed.TrySetResult();
            throw failure;
        });
        var dimension = Substitute.For<IDimension>();
        dimension.Id.Returns(1);
        var detached = false;
        var regionService = Substitute.For<IMapRegionService>();
        regionService.FindAllDimensions().Returns(new[] { dimension });
        regionService.FindRegionsByDimension(1).Returns([]);
        regionService.FindIdleRegionsByDimension(1).Returns(_ => detached ? [] : new[] { region });
        regionService.TryRemoveIdleMapRegion(1, 1, region).Returns(_ =>
        {
            detached = true;
            return true;
        });
        var service = CreateService(regionService, new TestLogger(_ => { }));

        await service.StartAsync(CancellationToken.None);
        try
        {
            await service.ProcessRegionsOnceAsync(new Dictionary<int, ICharacter>());
            await destructionFailed.Task;
            region.Received(1).Destroy();

            await service.ProcessRegionsOnceAsync(new Dictionary<int, ICharacter>());
            region.Received(1).Destroy();
            regionService.Received(1).TryRemoveIdleMapRegion(1, 1, region);
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    [TestMethod]
    public async Task ProcessRegionsOnceAsync_DoesNotSuspendVisibleCanonicalRegion()
    {
        var region = Substitute.For<IMapRegion>();
        region.Id.Returns(1);
        region.State.Returns(MapRegionState.Ready);
        region.CanSuspend().Returns(true);
        var character = Substitute.For<ICharacter>();
        character.Viewport.VisibleRegions.Returns(new[] { region });
        var dimension = Substitute.For<IDimension>();
        dimension.Id.Returns(0);
        var regionService = Substitute.For<IMapRegionService>();
        regionService.FindAllDimensions().Returns(new[] { dimension });
        regionService.FindRegionsByDimension(0).Returns(new[] { region });
        regionService.FindIdleRegionsByDimension(0).Returns([]);
        var service = CreateService(regionService);

        await service.ProcessRegionsOnceAsync(new Dictionary<int, ICharacter> { [42] = character });

        regionService.DidNotReceive().TrySuspendMapRegion(region);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task IdleCleanup_RetainsOccupiedDimensionsAndRetiresVacantDynamicRegions(bool promptly)
    {
        var clock = Substitute.For<TimeProvider>();
        clock.TimestampFrequency.Returns(TimeSpan.TicksPerSecond);
        long timestamp = 0;
        clock.GetTimestamp().Returns(_ => timestamp);
        using var provider = CreateServiceProvider(Substitute.For<INpcService>());
        var regions = new MapRegionService(provider, new LocationBuilder(), Substitute.For<IGameObjectBuilder>(),
            Substitute.For<IGroundItemBuilder>(), Substitute.For<ILogger<MapRegionService>>(), Substitute.For<IMapper>(),
            Substitute.For<IMapRegionLoadScheduler>(), Substitute.For<IRsTaskService>(), provider.GetRequiredService<IEntityStore>(), clock);
        Assert.IsTrue(regions.TryCreateDimension(out var temporary));
        var location = Location.Create(64, 64, 0, temporary!.Id);
        var dynamicRegion = regions.GetOrCreateMapRegion(location.RegionId, temporary.Id);
        dynamicRegion.MakeDynamic();
        dynamicRegion.MarkReady();
        var adjacent = regions.GetOrCreateMapRegion(Location.Create(128, 64, 0, temporary.Id).RegionId, temporary.Id);
        adjacent.MarkReady();
        var script = Substitute.For<IGameObjectScript>();
        script.CanSuspend().Returns(true);
        script.CanDestroy().Returns(true);
        var destroyed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        script.When(value => value.OnDestroy()).Do(_ => destroyed.TrySetResult());
        var definition = Substitute.For<IGameObjectDefinition>();
        definition.SizeX.Returns(2);
        definition.SizeY.Returns(1);
        definition.ClipType.Returns(1);
        var spanningObject = new GameObject(1, Location.Create(127, 65, 0, temporary.Id), 0,
            ShapeType.ComplexGroundDecoration, false, definition, script);
        dynamicRegion.Add(spanningObject);
        Assert.AreEqual(CollisionFlag.ObjectTile, adjacent.GetCollision(0, 1, 0) & CollisionFlag.ObjectTile);

        var overworld = regions.GetOrCreateMapRegion(location.RegionId, 0);
        overworld.MakeDynamic();
        overworld.MarkReady();
        var character = Substitute.For<ICharacter>();
        character.Location.Returns(Location.Create(256, 64, 0, temporary.Id));
        character.Viewport.VisibleRegions.Returns([]);
        var occupants = new Dictionary<int, ICharacter> { [1] = character };
        using var cleanup = CreateService(regions);
        await cleanup.ProcessRegionsOnceAsync(occupants);
        if (!promptly)
            timestamp = TimeSpan.FromMinutes(6).Ticks;
        await cleanup.ProcessRegionsOnceAsync(occupants);
        Assert.AreSame(dynamicRegion, regions.FindIdleRegionsByDimension(temporary.Id).Single(region => region.Id == dynamicRegion.Id));
        Assert.AreSame(overworld, regions.FindIdleRegionsByDimension(0).Single());

        var vacant = new Dictionary<int, ICharacter>();
        if (promptly)
        {
            Assert.IsFalse(regions.TryRemoveIdleDimension(temporary, regions.FindIdleRegionsByDimension(temporary.Id)));
            script.CanDestroy().Returns(false);
            cleanup.ReclaimWhenVacant(temporary);
            await cleanup.ProcessRegionsIfDueAsync(vacant);
            Assert.IsTrue(regions.FindAllDimensions().Contains(temporary));
            script.CanDestroy().Returns(true);
            await cleanup.ProcessRegionsIfDueAsync(vacant);
        }
        else
        {
            await cleanup.ProcessRegionsOnceAsync(vacant);
        }
        Assert.IsFalse(regions.FindAllDimensions().Contains(temporary));
        Assert.IsNotNull(regions.FindMapRegion(location.RegionId, 0));
        Assert.IsTrue(regions.TryCreateDimension(out var replacement));
        Assert.AreEqual(temporary.Id, replacement!.Id);
        var replacementRegion = regions.GetOrCreateMapRegion(adjacent.Id, replacement.Id);
        replacementRegion.FlagCollision(0, 1, 0, CollisionFlag.ObjectTile);

        await cleanup.StartAsync(CancellationToken.None);
        try
        {
            await destroyed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.AreEqual(CollisionFlag.ObjectTile, replacementRegion.GetCollision(0, 1, 0));
        }
        finally
        {
            await cleanup.StopAsync(CancellationToken.None);
        }
    }

    [TestMethod]
    public async Task ProcessRegionsOnceAsync_AfterVisibleRefresh_LeavesCanonicalRegionActiveForCollisionAndUpdates()
    {
        var loadScheduler = Substitute.For<IMapRegionLoadScheduler>();
        var npcService = Substitute.For<INpcService>();
        using var provider = CreateServiceProvider(npcService);
        var regionService = new MapRegionService(
            provider,
            new LocationBuilder(),
            Substitute.For<IGameObjectBuilder>(),
            Substitute.For<IGroundItemBuilder>(),
            Substitute.For<ILogger<MapRegionService>>(),
            Substitute.For<IMapper>(),
            loadScheduler,
            Substitute.For<IRsTaskService>(),
            provider.GetRequiredService<IEntityStore>());
        var location = Location.Create(64, 64, 0, 0);
        var region = regionService.GetOrCreateMapRegion(location.RegionId, location.Dimension);
        region.MarkReady();
        region.FlagCollision(location.RegionLocalX, location.RegionLocalY, location.Z, CollisionFlag.WallNorth);

        var character = Substitute.For<ICharacter>();
        character.Location.Returns(location);
        var mapSize = Substitute.For<IMapSize>();
        mapSize.Size.Returns(8);
        mapSize.Type.Returns(0);
        var viewport = new Viewport(character, regionService, mapSize);
        character.Viewport.Returns(viewport);

        viewport.RebuildView();
        Assert.AreSame(region, viewport.VisibleRegions.Single());
        Assert.IsTrue(regionService.TrySuspendMapRegion(region));

        viewport.RefreshVisibleRegions();

        Assert.AreSame(region, viewport.VisibleRegions.Single());
        Assert.AreSame(region, regionService.FindMapRegion(location.RegionId, location.Dimension));
        Assert.AreEqual(
            CollisionFlag.WallNorth,
            regionService.GetClippingFlag(location.X, location.Y, location.Z));

        var backgroundService = CreateService(regionService);
        await backgroundService.ProcessRegionsOnceAsync(new Dictionary<int, ICharacter> { [character.Index] = character });

        Assert.AreSame(region, regionService.FindMapRegion(location.RegionId, location.Dimension));
        Assert.IsEmpty(regionService.FindIdleRegionsByDimension(location.Dimension));
    }

    private static MapRegionBackgroundService CreateService(
        IMapRegionService regionService,
        ILogger<MapRegionBackgroundService>? logger = null) => new(
        regionService,
        logger ?? Substitute.For<ILogger<MapRegionBackgroundService>>());

    private sealed class TestLogger : ILogger<MapRegionBackgroundService>
    {
        private readonly Action<Exception?> _onError;

        public TestLogger(Action<Exception?> onError) => _onError = onError;

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                _onError(exception);
            }
        }

        private sealed class NullScope : IDisposable
        {
            public static NullScope Instance { get; } = new();

            public void Dispose() { }
        }
    }

    private static ServiceProvider CreateServiceProvider(INpcService npcService) => new ServiceCollection()
        .AddSingleton(npcService)
        .AddSingleton<IEntityStore, EntityStore>()
        .AddSingleton(Substitute.For<IRsTaskService>())
        .BuildServiceProvider();
}
