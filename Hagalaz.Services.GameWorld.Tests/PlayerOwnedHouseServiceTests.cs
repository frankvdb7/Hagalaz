using AutoMapper;
using Hagalaz.Characters.Messages;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Builders.HitSplat;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Scripts;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Configuration;
using Hagalaz.Services.GameWorld.Builders;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Logic.Characters;
using Hagalaz.Services.GameWorld.Model.Creatures;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Plugins;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;
using Hagalaz.Services.GameWorld.Store;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class PlayerOwnedHouseServiceTests
{
    private static Scenario CreatePlayer() => new(Substitute.For<ICharacter, IPlayerOwnedHouseOwner>());

    [TestMethod]
    public void HouseLayout_RoundTripsThroughTheTypedSnapshot()
    {
        using var player = CreatePlayer();
        using var restored = CreatePlayer();
        var binding = new PlayerOwnedHouseSnapshot();
        var plan = PlayerOwnedHousePlan.FromCompactLayout(PlayerOwnedHouseLayout.FurnishedParlour);
        var model = new CharacterModel { HousePlan = plan };
        binding.Hydrate(player.Owner, model);
        binding.Hydrate(restored.Owner, binding.Dehydrate(player.Owner, new CharacterModel()));
        Assert.AreEqual(plan, ((IPlayerOwnedHouseOwner)restored.Owner).HousePlan);
    }

    [TestMethod]
    public async Task Purchase_ChargesOnceAndEntryKeepsBothOwnersIsolated()
    {
        using var fixture = new Fixture();
        using var first = CreatePlayer();
        using var second = CreatePlayer();
        var owner = fixture.AddPlayer(first, 1, 2000);
        var other = fixture.AddPlayer(second, 2, 0, PlayerOwnedHouseLayout.Garden);
        Assert.AreEqual(BuyHouse, fixture.Houses.FindAction(owner, fixture.Portal, GameObjectClickType.Option1Click));

        fixture.Houses.Confirm(owner, fixture.Portal, BuyHouse);
        fixture.Houses.Confirm(owner, fixture.Portal, BuyHouse);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreEqual(1000, owner.Inventory.Items.GetCountById(995));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        fixture.Houses.Confirm(owner, fixture.Portal, EnterBuildingMode);
        fixture.Houses.Confirm(other, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0 && other.Location.Dimension != 0);
        Assert.AreNotEqual(owner.Location.Dimension, other.Location.Dimension);
        var ownerExit = fixture.Find(owner, 27, 27, 13405);
        var otherExit = fixture.Find(other, 27, 27, 13405);
        owner.Location.Returns(Location.Create(ownerExit.Location.X - 1, ownerExit.Location.Y, 0, owner.Location.Dimension));
        Assert.AreEqual(Leave, fixture.Houses.FindAction(owner, ownerExit, GameObjectClickType.Option1Click));
        Assert.IsNull(fixture.Houses.FindAction(owner, otherExit, GameObjectClickType.Option1Click));
        var otherDoor = fixture.Find(other, 31, 27, 15313);
        fixture.MoveNear(other, otherDoor);
        Assert.IsNull(fixture.Houses.FindAction(other, otherDoor, GameObjectClickType.Option5Click));
        Assert.AreEqual((2953, 3224, 0), (fixture.Houses.SnapshotReturnTile(owner)!.X, fixture.Houses.SnapshotReturnTile(owner)!.Y, fixture.Houses.SnapshotReturnTile(owner)!.Dimension));
    }

    [TestMethod]
    public async Task Purchase_PublishesAfterTheNormalRetryWhenImmediateHandoffFails()
    {
        using var fixture = new Fixture { FailNextSave = true };
        using var player = CreatePlayer();
        var character = fixture.AddPlayer(player, 1, 2000);
        fixture.Houses.Confirm(character, fixture.Portal, BuyHouse);
        await fixture.TickUntil(() => character.Inventory.Items.GetCountById(995) == 1000);
        Assert.AreEqual(0, fixture.Saves.Count);

        fixture.AcknowledgeNextCapture(character);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(1000, character.Inventory.Items.GetCountById(995));
        Assert.AreEqual(Enter, fixture.Houses.FindAction(character, fixture.Portal, GameObjectClickType.Option1Click));
    }

    [TestMethod]
    public async Task Enter_AbandonsTheLoadedDimensionWhenTheOwnerDisconnects()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var character = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseLayout.Garden);
        var release = new TaskCompletionSource<MapRegionTemplate>(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Loader.LoadAsync(7503, Arg.Any<int[]>(), Arg.Any<CancellationToken>()).Returns(release.Task);
        fixture.Houses.Confirm(character, fixture.Portal, Enter);
        fixture.Scheduler.Tick();
        _ = fixture.Loader.Received(1).LoadAsync(7503, Arg.Any<int[]>(), Arg.Any<CancellationToken>());

        Assert.IsTrue(fixture.Logouts.TryBeginLogout(character, out _));
        release.SetResult(Fixture.Template());
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, character.Location.Dimension);
        Assert.AreEqual(1, fixture.Maps.FindAllDimensions().Count);
    }

    [TestMethod]
    public async Task Building_RejectsPartialCostAndProjectsCommittedChairChangesOnce()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var character = fixture.AddPlayer(player, 1, 1000, PlayerOwnedHouseLayout.Garden);
        fixture.Houses.Confirm(character, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => character.Location.Dimension != 0);
        var gardenDoor = fixture.Find(character, 31, 27, 15313);
        fixture.MoveNear(character, gardenDoor);
        fixture.BuildRoom(character, gardenDoor, "Parlour", 0);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreEqual(0, character.Inventory.Items.GetCountById(995));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var hotspot = fixture.Find(character, 36, 27, 15412);
        fixture.MoveNear(character, hotspot);
        fixture.Give(character, 960, 2);
        fixture.Give(character, 2347, 1);
        fixture.Give(character, 1539, 2);
        fixture.Houses.Confirm(character, hotspot, BuildChair, 8309);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual((2, 2), (character.Inventory.Items.GetCountById(960), character.Inventory.Items.GetCountById(1539)));
        Assert.IsTrue(character.Inventory.TryRemoveItemExact(player.Builder.Create().WithId(1539).WithCount(1).Build()));
        fixture.Give(character, 8794, 1);
        fixture.Houses.Confirm(character, hotspot, BuildChair, 8309);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual((2, 1), (character.Inventory.Items.GetCountById(960), character.Inventory.Items.GetCountById(1539)));
        Assert.AreEqual(0d, character.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        fixture.Give(character, 4820, 1);
        fixture.Houses.Confirm(character, hotspot, BuildChair, 8309);
        fixture.Houses.Confirm(character, hotspot, BuildChair, 8309);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        Assert.AreSame(hotspot, fixture.Find(character, 36, 27, 15412));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        var chair = fixture.Find(character, 36, 27, 13581);
        Assert.AreEqual(66d, character.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.AreEqual((0, 0, 0), (character.Inventory.Items.GetCountById(960), character.Inventory.Items.GetCountById(1539),
            character.Inventory.Items.GetCountById(4820)));

        fixture.Houses.Confirm(character, chair, RemoveChair);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreSame(hotspot, fixture.Find(character, 36, 27, 15412));
        Assert.AreEqual(66d, character.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var exit = fixture.Find(character, 27, 27, 13405);
        fixture.MoveNear(character, exit);
        fixture.Houses.Confirm(character, exit, Leave);
        await fixture.TickUntil(() => character.Location.Dimension == 0);
        Assert.AreEqual((2953, 3224, 0), (character.Location.X, character.Location.Y, character.Location.Z));
        Assert.IsNull(fixture.Houses.SnapshotReturnTile(character));
    }

    [TestMethod]
    public async Task ChairChoices_CheckLevelAndRestoreIndependentHotspotsOnReentry()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseLayout.EmptyParlour);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 960, 2);
        fixture.Give(owner, 1539, 2);
        fixture.Give(owner, 8778, 2);
        fixture.Houses.Confirm(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var west = fixture.Find(owner, 34, 28, 15410);
        fixture.MoveNear(owner, west);
        fixture.Houses.Confirm(owner, west, BuildChair, 8312);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(2, owner.Inventory.Items.GetCountById(8778));
        Assert.IsEmpty(fixture.Saves);

        fixture.Houses.Confirm(owner, west, BuildChair, 8309);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 19);
        var northEast = fixture.Find(owner, 37, 28, 15411);
        fixture.MoveNear(owner, northEast);
        fixture.Houses.Confirm(owner, northEast, BuildChair, 8312);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(186d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.Confirm(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.Confirm(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var crude = fixture.Find(owner, 34, 28, 13581);
        fixture.MoveNear(owner, crude);
        fixture.Houses.Confirm(owner, crude, RemoveChair);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(15410, fixture.Find(owner, 34, 28, 15410).Id);
        Assert.AreEqual(13584, fixture.Find(owner, 37, 28, 13584).Id);
        Assert.AreEqual(15412, fixture.Find(owner, 36, 27, 15412).Id);
        Assert.AreEqual(186d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
    }

    [TestMethod]
    public async Task RoomChoices_RotateAndConnectThenRemoveWithoutRefund()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 7000, PlayerOwnedHouseLayout.Garden);
        fixture.Houses.Confirm(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var door = fixture.Find(owner, 27, 31, 15314);
        fixture.MoveNear(owner, door);
        var offers = fixture.Houses.FindRoomOptions(owner, door, BuildRoom);
        CollectionAssert.AreEquivalent(new[] { 0, 3 }, offers.Where(offer => offer.RoomKey == "Kitchen").Select(offer => offer.Rotation).ToArray());

        fixture.BuildRoom(owner, door, "Kitchen", 3);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(7000, owner.Inventory.Items.GetCountById(995));
        Assert.IsEmpty(fixture.Saves);

        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 5);
        fixture.BuildRoom(owner, door, "Kitchen", 3);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreSame(door, fixture.Find(owner, 27, 31, 15314));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        Assert.AreEqual(3, region.FindRegionPartByLocalPart(3, 4, 0)!.Rotation);
        Assert.IsFalse(region.FindGameObjects(27, 31, 0).Any(obj => obj.Id == 15314));
        Assert.IsFalse(region.FindGameObjects(27, 32, 0).Any(obj => obj.ShapeType == ShapeType.Wall));

        var staleOffer = offers.Single(offer => offer.RoomKey == "Kitchen" && offer.Rotation == 3);
        fixture.Houses.ConfirmRoom(owner, door, BuildRoom, staleOffer);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);

        var secondDoor = region.FindGameObjects(31, 35, 0).Single(obj => obj.ShapeType == ShapeType.Wall);
        fixture.MoveNear(owner, secondDoor);
        fixture.BuildRoom(owner, secondDoor, "Parlour", 0);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var currentExit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, currentExit);
        var leaf = fixture.Houses.FindRoomOptions(owner, currentExit, RemoveRoom).Single();
        Assert.AreEqual("Parlour", leaf.RoomKey);
        fixture.Houses.ConfirmRoom(owner, currentExit, RemoveRoom, leaf);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        var kitchen = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Single();
        Assert.AreEqual("Kitchen", kitchen.RoomKey);
        fixture.Houses.ConfirmRoom(owner, exit, RemoveRoom, kitchen);
        await fixture.TickUntil(() => fixture.Saves.Count == 4);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.IsFalse(region.FindRegionPartByLocalPart(3, 4, 0)!.HasDrawSource);
        Assert.AreEqual(15314, fixture.Find(owner, 27, 31, 15314).Id);
        Assert.AreEqual(1000, owner.Inventory.Items.GetCountById(995));
        exit = fixture.Find(owner, 27, 27, 13405);
        Assert.IsEmpty(fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom));
    }

    [TestMethod]
    public async Task AcknowledgementAfterRetirement_DoesNotUpdateAReusedDimension()
    {
        using var fixture = new Fixture();
        using var first = CreatePlayer();
        using var second = CreatePlayer();
        var owner = fixture.AddPlayer(first, 1, 1000, PlayerOwnedHouseLayout.Garden);
        var other = fixture.AddPlayer(second, 2, 0, PlayerOwnedHouseLayout.Garden);
        fixture.Houses.Confirm(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var oldId = owner.Location.Dimension;
        var oldRegion = fixture.Maps.FindMapRegion(owner.Location.RegionId, oldId)!;
        var door = fixture.Find(owner, 31, 27, 15313);
        fixture.MoveNear(owner, door);
        fixture.BuildRoom(owner, door, "Parlour", 0);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.Confirm(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        var dimension = fixture.Maps.FindAllDimensions().Single(value => value.Id == oldId);
        Assert.IsTrue(fixture.Maps.TryRemoveMapRegion(oldRegion.Id, oldId, oldRegion));
        oldRegion.Destroy();
        Assert.IsTrue(fixture.Maps.TryRemoveEmptyDimension(dimension));

        fixture.Houses.Confirm(other, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => other.Location.Dimension == oldId);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var replacement = fixture.Maps.FindMapRegion(other.Location.RegionId, oldId)!;
        Assert.IsFalse(replacement.FindRegionPartByLocalPart(4, 3, 0)?.HasDrawSource ?? false);
        fixture.MoveNear(other, door);
        Assert.IsNull(fixture.Houses.FindAction(other, door, GameObjectClickType.Option5Click));

        fixture.Houses.Confirm(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        Assert.AreEqual(15412, fixture.Find(owner, 36, 27, 15412).Id);
    }

    [TestMethod]
    public async Task Leave_ReclaimsTheVacatedPrivateDimensionAfterTheNormalIdlePeriod()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseLayout.Garden);
        fixture.Houses.Confirm(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var oldId = owner.Location.Dimension;
        var exit = fixture.Find(owner, 27, 27, 13405);

        fixture.MoveNear(owner, exit);
        fixture.Houses.Confirm(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);

        using var cleanup = new MapRegionBackgroundService(fixture.Maps, NullLogger<MapRegionBackgroundService>.Instance);
        await cleanup.ProcessRegionsOnceAsync(new Dictionary<int, ICharacter> { [owner.Index] = owner });
        Assert.IsTrue(fixture.Maps.FindAllDimensions().Any(dimension => dimension.Id == oldId));

        fixture.Clock.Advance(TimeSpan.FromMinutes(6));
        await cleanup.ProcessRegionsOnceAsync(new Dictionary<int, ICharacter> { [owner.Index] = owner });
        Assert.IsFalse(fixture.Maps.FindAllDimensions().Any(dimension => dimension.Id == oldId));
    }

    private sealed class Fixture : IDisposable
    {
        private static readonly Lazy<ServiceDescriptor> ConstructionRegistration = new(() =>
        {
            var assembly = PluginAssemblyLoader.LoadAll(Path.Join(AppContext.BaseDirectory, "plugins"))
                .Single(plugin => plugin.GetName().Name == "Hagalaz.Game.Scripts");
            var startup = assembly.GetTypes().Single(type => typeof(IPluginStartup).IsAssignableFrom(type) && !type.IsAbstract);
            var registrations = new ServiceCollection();
            ((IPluginStartup)Activator.CreateInstance(startup)!).Configure(registrations);
            return registrations.Single(service => service.ServiceType == typeof(IConstructionSkillService));
        });

        private readonly ServiceProvider _services;
        private readonly CharacterPersistenceState _state = new();
        private readonly ICharacterStore _characters = Substitute.For<ICharacterStore>();
        private readonly Scenario _itemScenario = new();
        public readonly List<CharacterPersistenceReceipt> Saves = [];
        public readonly RsTaskService Scheduler = new(NullLogger<RsTaskService>.Instance);
        public readonly IdleClock Clock = new();
        public readonly CharacterLogoutState Logouts = new();
        public readonly IMapRegionTemplateLoader Loader = Substitute.For<IMapRegionTemplateLoader>();
        public bool FailNextSave { get; set; }
        public MapRegionService Maps { get; }
        public PlayerOwnedHouseService Houses { get; }
        public IGameObject Portal { get; }

        public Fixture()
        {
            var template = Template();
            Loader.LoadAsync(7503, Arg.Any<int[]>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(template));
            var objectService = Substitute.For<IGameObjectService>();
            IReadOnlyDictionary<int, IGameObjectDefinition> objects = new Dictionary<int, IGameObjectDefinition>
            {
                [13405] = Definition(), [13581] = Definition(), [13584] = Definition()
            };
            objectService.FindGameObjectDefinitionsByIdsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(objects));
            var definitions = Substitute.For<IConstructionCatalog>();
            definitions.Rooms.Returns([
                new ConstructionRoomDefinition("Garden", "Garden", 1, 1000, 232, 633),
                new ConstructionRoomDefinition("Parlour", "Parlour", 1, 1000, 232, 639),
                new ConstructionRoomDefinition("Kitchen", "Kitchen", 5, 5000, 234, 639)
            ]);
            definitions.Chairs.Returns([
                new ConstructionChairDefinition("CrudeWoodenChair", 13581, 8309, 1, 960, 2, [1539, 4820], 2, 2347, 8794, 66),
                new ConstructionChairDefinition("OakChair", 13584, 8312, 19, 8778, 2, [], 0, 2347, 8794, 120)
            ]);
            var dehydrate = Substitute.For<ICharacterDehydrationService>();
            dehydrate.Dehydrate(Arg.Any<ICharacter>()).Returns(new CharacterModel());
            var persistence = Substitute.For<ICharacterPersistenceService>();
            persistence.PersistAsync(Arg.Any<uint>(), Arg.Any<CharacterModel>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    if (FailNextSave)
                    {
                        FailNextSave = false;
                        return Task.FromException<CharacterPersistenceReceipt?>(new InvalidOperationException("Outbox unavailable"));
                    }
                    var receipt = new CharacterPersistenceReceipt(call.Arg<uint>(), Guid.NewGuid(), call.Arg<CharacterModel>().SnapshotRevision);
                    _state.MarkPending(receipt.MasterId, "snapshot", receipt);
                    Saves.Add(receipt);
                    return Task.FromResult<CharacterPersistenceReceipt?>(receipt);
                });
            var scripts = Substitute.For<IGameObjectScriptProvider>();
            scripts.GetGameObjectScriptTypeById(Arg.Any<int>()).Returns(typeof(IGameObjectScript));
            var services = new ServiceCollection()
                .AddLogging()
                .AddSingleton<IItemBuilder>(_itemScenario.Builder)
                .AddTransient(_ =>
                {
                    var script = Substitute.For<IGameObjectScript>();
                    script.CanSuspend().Returns(true);
                    script.CanDestroy().Returns(true);
                    return script;
                })
                .AddSingleton<INpcService>(Substitute.For<INpcService>())
                .AddSingleton<IEntityStore, EntityStore>()
                .AddSingleton<IMapRegionLoadScheduler>(Substitute.For<IMapRegionLoadScheduler>())
                .AddSingleton<IRsTaskService>(Scheduler)
                .AddSingleton(Loader)
                .AddSingleton(objectService)
                .AddSingleton(dehydrate)
                .AddSingleton(persistence);
            services.Add(ConstructionRegistration.Value);
            _services = services.BuildServiceProvider();
            var builder = new GameObjectBuilder(_services, scripts);
            Maps = new MapRegionService(_services, new LocationBuilder(), builder, Substitute.For<IGroundItemBuilder>(),
                NullLogger<MapRegionService>.Instance, Substitute.For<IMapper>(), _services.GetRequiredService<IMapRegionLoadScheduler>(),
                Scheduler, _services.GetRequiredService<IEntityStore>(), Clock);
            Houses = new(Maps, builder, _services.GetRequiredService<IConstructionSkillService>(), definitions, _characters, Logouts,
                _state, _services.GetRequiredService<IServiceScopeFactory>(), Scheduler, NullLogger<PlayerOwnedHouseService>.Instance);
            var entrance = Location.Create(2951, 3222, 0);
            var region = Maps.GetOrCreateMapRegion(entrance.RegionId, 0);
            region.MarkReady();
            Portal = builder.Create().WithId(15478).WithLocation(entrance).WithDefinition(Definition()).Build();
            region.Add(Portal);
        }

        public ICharacter AddPlayer(Scenario player, uint id, int coins, PlayerOwnedHouseLayout layout = PlayerOwnedHouseLayout.Unowned)
        {
            var character = player.Owner;
            var session = Substitute.For<IGameSession>();
            var inventory = new InventoryContainer(character, 28, Maps, Substitute.For<IGroundItemBuilder>(), player.Builder);
            character.MasterId.Returns(id);
            character.Session.Returns(session);
            character.Location.Returns(Location.Create(2953, 3224, 0));
            ((IPlayerOwnedHouseOwner)character).HousePlan = PlayerOwnedHousePlan.FromCompactLayout(layout);
            var statistics = new CharacterStatistics(character, Options.Create(new CombatOptions()),
                Options.Create(new SkillOptions { ExpRate = 1 }), Substitute.For<IHitSplatBuilder>(), new CreatureCombatRules());
            character.Statistics.Returns(statistics);
            character.Inventory.Returns(inventory);
            var pouch = new MoneyPouchContainer(character, player.Builder);
            character.MoneyPouch.Returns(pouch);
            var bus = new InMemoryEventBus();
            character.RegisterEventHandler(Arg.Any<EventHappened<WalkAllowEvent>>()).Returns(call => bus.Listen(call.Arg<EventHappened<WalkAllowEvent>>()));
            character.RegisterEventHandler(Arg.Any<EventHappened<CreatureLocationChangedEvent>>()).Returns(call => bus.Listen(call.Arg<EventHappened<CreatureLocationChangedEvent>>()));
            character.RegisterEventHandler(Arg.Any<EventHappened<CreatureDestroyedEvent>>()).Returns(call => bus.Listen(call.Arg<EventHappened<CreatureDestroyedEvent>>()));
            character.UnregisterEventHandler<WalkAllowEvent>(Arg.Any<EventHappened>()).Returns(call => bus.StopListen<WalkAllowEvent>(call.Arg<EventHappened>()));
            character.UnregisterEventHandler<CreatureLocationChangedEvent>(Arg.Any<EventHappened>())
                .Returns(call => bus.StopListen<CreatureLocationChangedEvent>(call.Arg<EventHappened>()));
            character.UnregisterEventHandler<CreatureDestroyedEvent>(Arg.Any<EventHappened>()).Returns(call => bus.StopListen<CreatureDestroyedEvent>(call.Arg<EventHappened>()));
            var movement = Substitute.For<IMovement>();
            character.Movement.Returns(movement);
            movement.When(value => value.Teleport(Arg.Any<ITeleport>())).Do(call =>
            {
                var previous = character.Location;
                character.Location.Returns(call.Arg<ITeleport>().Location);
                bus.SendEvent(new CreatureLocationChangedEvent(character, previous));
            });
            _characters.FindByMasterId(id).Returns(character);
            _state.InitializeRevision(id, 0);
            if (coins > 0)
                Give(character, 995, coins);
            return character;
        }

        public void Give(ICharacter character, int id, int count) =>
            Assert.IsTrue(character.Inventory.AddItem(_itemScenario.Builder.Create().WithId(id).WithCount(count).Build()));

        public IGameObject Find(ICharacter character, int x, int y, int id) =>
            Maps.FindMapRegion(character.Location.RegionId, character.Location.Dimension)!.FindGameObjects(x, y, 0).Single(obj => obj.Id == id);

        public void MoveNear(ICharacter character, IGameObject target) =>
            character.Location.Returns(Location.Create(target.Location.X - 1, target.Location.Y, 0, target.Location.Dimension));

        public void BuildRoom(ICharacter character, IGameObject target, string key, int rotation)
        {
            var option = Houses.FindRoomOptions(character, target, PlayerOwnedHouseAction.BuildRoom)
                .Single(option => option.RoomKey == key && option.Rotation == rotation);
            Houses.ConfirmRoom(character, target, PlayerOwnedHouseAction.BuildRoom, option);
        }

        public void Acknowledge()
        {
            var receipt = Saves[^1];
            _state.Acknowledge(receipt.MasterId, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        }

        public void AcknowledgeNextCapture(ICharacter character)
        {
            var revision = _state.NextRevision(character.MasterId);
            var receipt = new CharacterPersistenceReceipt(character.MasterId, Guid.NewGuid(), revision);
            _state.MarkPending(character.MasterId, "retry", receipt);
            _state.Acknowledge(receipt.MasterId, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        }

        public async Task TickUntil(Func<bool> done)
        {
            for (var tick = 0; tick < 100; tick++)
            {
                Scheduler.Tick();
                if (done())
                    return;
                await Task.Delay(1);
            }
            Assert.Fail("The scheduled house interaction did not finish.");
        }

        public static MapRegionTemplate Template() => new(7503,
        [
            new(15361, 3, 11, 0, 1, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15313, 7, 11, 0, 2, ShapeType.Wall, Definition(), true),
            new(15314, 7, 12, 0, 2, ShapeType.Wall, Definition(), true),
            new(15314, 3, 15, 0, 1, ShapeType.Wall, Definition(), true),
            new(15313, 4, 15, 0, 1, ShapeType.Wall, Definition(), true),
            new(15314, 0, 59, 0, 0, ShapeType.Wall, Definition(), true),
            new(15313, 0, 60, 0, 0, ShapeType.Wall, Definition(), true),
            new(15410, 2, 60, 0, 2, ShapeType.GroundDefault, Definition(), true),
            new(15411, 5, 60, 0, 1, ShapeType.GroundDefault, Definition(), true),
            new(15412, 4, 59, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15314, 16, 59, 0, 0, ShapeType.Wall, Definition(), true),
            new(15313, 16, 60, 0, 0, ShapeType.Wall, Definition(), true),
            new(15313, 19, 56, 0, 3, ShapeType.Wall, Definition(), true),
            new(15314, 20, 56, 0, 3, ShapeType.Wall, Definition(), true)
        ], []);

        private static IGameObjectDefinition Definition()
        {
            var definition = Substitute.For<IGameObjectDefinition>();
            definition.SizeX.Returns(1);
            definition.SizeY.Returns(1);
            return definition;
        }

        public void Dispose()
        {
            _services.Dispose();
            _itemScenario.Dispose();
        }
    }

    private sealed class IdleClock : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _timestamp;
        public void Advance(TimeSpan amount) => _timestamp += amount.Ticks;
    }
}
