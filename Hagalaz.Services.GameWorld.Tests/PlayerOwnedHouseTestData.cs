using AutoMapper;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Characters.Messages;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Builders.HitSplat;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Logic.Dehydrations;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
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
using Hagalaz.Services.GameWorld.Data.Model;
using Hagalaz.Services.GameWorld.Logic.Characters;
using Hagalaz.Services.GameWorld.Logic.Characters.Model;
using Hagalaz.Services.GameWorld.Logic.Dehydrators;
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

internal static class PlayerOwnedHouseTestData
{
    public static PlayerOwnedHousePlan StarterPlan { get; } = new(PlayerOwnedHousePlan.CurrentVersion,
        new HouseRoomPosition(ConstructionTestDefinitions.HouseContent.StarterRoomPosition.X,
            ConstructionTestDefinitions.HouseContent.StarterRoomPosition.Y, ConstructionTestDefinitions.HouseContent.StarterRoomPosition.Floor),
        [new HouseRoomPlacement(new HouseRoomPosition(ConstructionTestDefinitions.HouseContent.StarterRoomPosition.X,
            ConstructionTestDefinitions.HouseContent.StarterRoomPosition.Y, ConstructionTestDefinitions.HouseContent.StarterRoomPosition.Floor),
            ConstructionTestDefinitions.HouseContent.StarterRoomKey.Value, 0, [])]);

    public static Scenario CreatePlayer() => new(Substitute.For<ICharacter, IPlayerOwnedHouseOwner, IDehydratable<HydratedItemCollectionDto>>());

    public static PlayerOwnedHousePlan ParlourPlan => StarterPlan with
    {
        Rooms = StarterPlan.Rooms.Add(new(new(4, 3, 0), "Parlour", 0, []))
    };

    internal sealed class Fixture : IDisposable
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
        private readonly Dictionary<int, ICharacter> _players = [];
        private readonly Scenario _itemScenario = new();
        public readonly List<CharacterPersistenceReceipt> Saves = [];
        public readonly List<CharacterModel> PersistedSnapshots = [];
        public readonly RsTaskService Scheduler = new(NullLogger<RsTaskService>.Instance);
        private readonly IdleClock Clock = new();
        public readonly CharacterLogoutState Logouts = new();
        public readonly IMapRegionTemplateLoader Loader = Substitute.For<IMapRegionTemplateLoader>();
        public readonly ICharacterDehydrationService Dehydration = Substitute.For<ICharacterDehydrationService>();
        public bool FailNextSave { get; set; }
        public MapRegionService Maps { get; }
        public PlayerOwnedHouseService Houses { get; }
        public HouseVisitService Visits { get; }
        public IConstructionCatalog Definitions { get; private set; } = null!;
        public IGameObject Portal { get; }

        public MapRegionBackgroundService Cleanup { get; }
        public int? FailNextSpawnOf { get; set; }

        public Fixture(int? missingHotspot = null, bool swapChairMarkers = false)
        {
            foreach (var id in new[] { 960, 1761, 8778, 8782, 8790, 8496, 8502, 8508, 8510 })
            {
                _itemScenario.DefineItem(id, stackable: false);
            }
            var template = Template();
            if (missingHotspot is { } missing)
                template = new MapRegionTemplate(template.RegionId, template.SourceObjects.Where(obj => obj.Id != missing), template.BlockedTiles);
            Loader.LoadAsync(7503, Arg.Any<int[]>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(template));
            var objectService = Substitute.For<IGameObjectService>();
            IReadOnlyDictionary<int, IGameObjectDefinition> objects = new Dictionary<int, IGameObjectDefinition>
            {
                [13405] = Definition(), [13581] = Definition(), [13584] = Definition(), [13587] = Definition(), [13704] = Definition(), [13706] = Definition(), [13707] = Definition(), [13708] = Definition(), [13528] = Definition(), [13578] = Definition(),
                [13551] = Definition(), [13558] = Definition(), [13559] = Definition(), [13573] = Definition(), [13299] = Definition(), [13300] = Definition(),
                [13609] = Definition(), [13588] = Definition(), [13589] = Definition(), [13590] = Definition(), [13597] = Definition(),
                [13603] = Definition()
            };
            objectService.FindGameObjectDefinitionsByIdsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(objects));
            var definitions = Substitute.For<IConstructionCatalog>();
            Definitions = definitions;
            definitions.HouseContent.Returns(ConstructionTestDefinitions.HouseContent);
            definitions.Progression.Returns(new ConstructionProgression(1000, 3, 20,
                [new(15, 4), new(30, 5), new(45, 6), new(60, 7)],
                [new(1, 20), new(38, 21), new(44, 22), new(50, 23), new(56, 24), new(62, 25), new(68, 26),
                    new(74, 27), new(80, 28), new(86, 29), new(92, 30), new(96, 31), new(99, 32)]));
            definitions.Rooms.Returns([
                ConstructionTestDefinitions.Room("Garden", "Garden", 1, 1000, 232, 633),
                ConstructionTestDefinitions.Room("Parlour", "Parlour", 1, 1000, 232, 639),
                ConstructionTestDefinitions.Room("Kitchen", "Kitchen", 5, 5000, 234, 639),
                ConstructionTestDefinitions.Room("DiningRoom", "Dining room", 10, 5000, 236, 639),
                ConstructionTestDefinitions.Room("Workshop", "Workshop", 15, 10000, 232, 637)
            ]);
            definitions.Hotspots.Returns([
                ConstructionTestDefinitions.Hotspot("Parlour", "ChairWest", "Chair", swapChairMarkers ? 15412 : 15410),
                ConstructionTestDefinitions.Hotspot("Parlour", "ChairNorthEast", "Chair", 15411),
                ConstructionTestDefinitions.Hotspot("Parlour", "ChairEast", "Chair", swapChairMarkers ? 15410 : 15412),
                ConstructionTestDefinitions.Hotspot("Parlour", "Fireplace", "Fireplace", 15418),
                ConstructionTestDefinitions.Hotspot("Parlour", "Rug", "Rug", 15413, 15414, 15415),
                ConstructionTestDefinitions.Hotspot("Parlour", "Bookcase", "Bookcase", 15416),
                ConstructionTestDefinitions.Hotspot("Parlour", "Curtains", "Curtain", 15419),
                ConstructionTestDefinitions.Hotspot("Workshop", "Workbench", "Workbench", 15439, 15440),
                ConstructionTestDefinitions.Hotspot("Kitchen", "Stove", "KitchenStove", 15398),
                ConstructionTestDefinitions.Hotspot("Kitchen", "Table", "KitchenTable", 15405),
                ConstructionTestDefinitions.Hotspot("Kitchen", "Shelf", "KitchenShelf", 15399, 15400),
                ConstructionTestDefinitions.Hotspot("Kitchen", "Barrel", "KitchenBarrel", 15401),
                ConstructionTestDefinitions.Hotspot("DiningRoom", "Table", "DiningTable", 15298),
                ConstructionTestDefinitions.Hotspot("DiningRoom", "BenchNorth", "DiningBench", 15299),
                ConstructionTestDefinitions.Hotspot("DiningRoom", "BenchSouth", "DiningBench", 15300),
            ]);
            definitions.Furniture.Returns([
                ConstructionTestDefinitions.Furniture("CrudeWoodenChair", 13581, 8309, 1, [new(960, 2)], [1539, 4820], 2, 2347, 8794, 66, FlatpackItemId: 8496),
                ConstructionTestDefinitions.Furniture("OakChair", 13584, 8312, 19, [new(8778, 2)], [], 0, 2347, 8794, 120, FlatpackItemId: 8502),
                ConstructionTestDefinitions.Furniture("MahoganyArmchair", 13587, 8315, 50, [new(8782, 2)], [], 0, 2347, 8794, 280, FlatpackItemId: 8508),
                ConstructionTestDefinitions.Furniture("Firepit", 13528, 8216, 5, [new(2353, 1), new(1761, 2)], [], 0, 2347, 8794, 40, "KitchenStove"),
                ConstructionTestDefinitions.Furniture("OakKitchenTable", 13578, 8247, 32, [new(8778, 3)], [], 0, 2347, 8794, 180, "KitchenTable", FlatpackItemId: 8530),
                ConstructionTestDefinitions.Furniture("TeakShelves2", 13551, 8229, 67, [new(8780, 3), new(1761, 6), new(8784, 2)], [], 0,
                    2347, 8794, 930, "KitchenShelf", CompanionObjectId: 13558),
                ConstructionTestDefinitions.Furniture("PumpAndDrain", 13559, 8230, 7, [new(2353, 5)], [], 0, 2347, 8794, 100, "KitchenSink"),
                ConstructionTestDefinitions.Furniture("ChefsDelightBarrel", 13573, 8244, 48, [new(8778, 3), new(5755, 8), new(2353, 2)], [], 0,
                    2347, 8794, 224, "KitchenBarrel", FlatpackItemId: 8526, RequiredCookingLevel: 54),
                ConstructionTestDefinitions.Furniture("OpulentDiningTable", 13299, 8121, 72, [new(8782, 6), new(8790, 4), new(8784, 4), new(8786, 2)],
                    [], 0, 2347, 8794, 3100, "DiningTable", FlatpackItemId: 8560),
                ConstructionTestDefinitions.Furniture("WoodenDiningBench", 13300, 8108, 10, [new(960, 4)], [1539, 4820], 4,
                    2347, 8794, 115, "DiningBench", FlatpackItemId: 8562),
                ConstructionTestDefinitions.Furniture("ClayFireplace", 13609, 8325, 3, [new(1761, 3)], [], 0, 2347, 8794, 30, "Fireplace"),
                ConstructionTestDefinitions.Furniture("BrownRug", 13590, 8316, 2, [new(8790, 2)], [], 0, 2347, 8794, 30,
                    "Rug", CompanionObjectId: 13589, Content: new ConstructionFurnitureContent([], RugCornerObjectId: 13588)),
                ConstructionTestDefinitions.Furniture("WoodenBookcase", 13597, 8319, 4, [new(960, 4)], [1539, 4820], 4, 2347,
                    8794, 115, "Bookcase", FlatpackItemId: 8510),
                ConstructionTestDefinitions.Furniture("TornCurtains", 13603, 8322, 2, [new(960, 3), new(8790, 3)], [1539, 4820], 3, 2347,
                    8794, 132, "Curtain"),
                ConstructionTestDefinitions.Furniture("WoodenWorkbench", 13704, 8375, 17, [new(960, 5)], [1539, 4820], 5, 2347, 8794, 143,
                    "Workbench", FlatpackLevelLimit: 20),
                ConstructionTestDefinitions.Furniture("SteelFramedWorkbench", 13706, 8377, 46, [new(8778, 6), new(2353, 4)], [], 0,
                    2347, 8794, 440, "Workbench", FlatpackLevelLimit: 60),
                ConstructionTestDefinitions.Furniture("WorkbenchWithVice", 13707, 8378, 62, [new(8778, 2), new(2353, 1)], [], 0,
                    2347, 8794, 140, "Workbench", "SteelFramedWorkbench", FlatpackLevelLimit: 80),
                ConstructionTestDefinitions.Furniture("WorkbenchWithLathe", 13708, 8379, 77, [new(8778, 2), new(2353, 1)], [], 0,
                    2347, 8794, 140, "Workbench", "WorkbenchWithVice", FlatpackLevelLimit: 99)
            ]);
            Dehydration.Dehydrate(Arg.Any<ICharacter>()).Returns(new CharacterModel());
            var persistence = Substitute.For<ICharacterPersistenceService>();
            persistence.PersistAsync(Arg.Any<uint>(), Arg.Any<CharacterModel>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    if (FailNextSave)
                    {
                        FailNextSave = false;
                        return Task.FromException<CharacterPersistenceReceipt?>(new InvalidOperationException("Outbox unavailable"));
                    }
                    var snapshot = call.Arg<CharacterModel>()!;
                    var receipt = new CharacterPersistenceReceipt(call.Arg<uint>(), Guid.NewGuid(), snapshot.SnapshotRevision);
                    _state.MarkPending(receipt.MasterId, "snapshot", receipt);
                    Saves.Add(receipt);
                    PersistedSnapshots.Add(snapshot);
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
                    IGameObject? owner = null;
                    script.When(x => x.Initialize(Arg.Any<IGameObject>())).Do(call => owner = call.Arg<IGameObject>());
                    script.When(x => x.OnSpawn()).Do(_ =>
                    {
                        if (FailNextSpawnOf is not { } id || owner?.Id != id)
                            return;
                        FailNextSpawnOf = null;
                        throw new InvalidOperationException("Injected house furniture spawn failure.");
                    });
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
                .AddSingleton(Dehydration)
                .AddSingleton(persistence)
                .AddSingleton<ICharacterLogoutService>(CreateWorkerLogoutService())
                .AddSingleton(_state)
                .AddScoped<CharacterSnapshotCapture>()
                .AddSingleton(definitions.HouseContent)
                .AddSingleton<IConstructionCatalog>(definitions);
            services.Add(ConstructionRegistration.Value);
            _services = services.BuildServiceProvider();
            var builder = new GameObjectBuilder(_services, scripts);
            Maps = new MapRegionService(_services, new LocationBuilder(), builder, Substitute.For<IGroundItemBuilder>(),
                NullLogger<MapRegionService>.Instance, Substitute.For<IMapper>(), _services.GetRequiredService<IMapRegionLoadScheduler>(),
                Scheduler, _services.GetRequiredService<IEntityStore>(), Clock);
            Cleanup = new(Maps, NullLogger<MapRegionBackgroundService>.Instance);
            var scopeFactory = _services.GetRequiredService<IServiceScopeFactory>();
            var snapshots = new CharacterSnapshotCommitter(_state, scopeFactory, NullLogger<CharacterSnapshotCommitter>.Instance);
            var scenePreparer = new HouseScenePreparer(Maps, definitions, scopeFactory);
            var visits = new HouseVisitService(Maps, Cleanup, builder, _services.GetRequiredService<IConstructionSkillService>(), _characters, Logouts, scenePreparer,
                snapshots, NullLogger<HouseVisitService>.Instance);
            Visits = visits;
            Houses = new(_services.GetRequiredService<IConstructionSkillService>(), definitions, snapshots, Scheduler, visits,
                new HouseRoomConstructionService(_services.GetRequiredService<IConstructionSkillService>(), visits, scenePreparer),
                new HouseFurnitureConstructionService(_services.GetRequiredService<IConstructionSkillService>(), snapshots, visits));
            var entrance = Location.Create(2951, 3222, 0);
            var region = Maps.GetOrCreateMapRegion(entrance.RegionId, 0);
            region.MarkReady();
            Portal = builder.Create().WithId(15478).WithLocation(entrance).WithDefinition(Definition()).Build();
            region.Add(Portal);
        }

        public ICharacter AddPlayer(Scenario player, uint id, int coins, PlayerOwnedHousePlan? plan = null)
        {
            var character = player.Owner;
            var session = Substitute.For<IGameSession>();
            var inventory = new InventoryContainer(character, 28, Maps, Substitute.For<IGroundItemBuilder>(), player.Builder);
            character.MasterId.Returns(id);
            character.Session.Returns(session);
            character.Location.Returns(Location.Create(2953, 3224, 0));
            ((IPlayerOwnedHouseOwner)character).HousePlan = plan ?? PlayerOwnedHousePlan.Unowned;
            var statistics = new CharacterStatistics(character, Options.Create(new CombatOptions()),
                Options.Create(new SkillOptions { ExpRate = 1 }), Substitute.For<IHitSplatBuilder>(), new CreatureCombatRules());
            character.Statistics.Returns(statistics);
            character.Inventory.Returns(inventory);
            if (character is IDehydratable<HydratedItemCollectionDto> hydratedItems)
            {
                hydratedItems.Dehydrate().Returns(_ => new HydratedItemCollectionDto
                {
                    Inventory = ((IDehydratable<IReadOnlyList<HydratedItemDto>>)inventory).Dehydrate(),
                    Bank = [], FamiliarInventory = [], Equipment = [], Rewards = [], MoneyPouch = []
                });
            }
            var pouch = new MoneyPouchContainer(character, player.Builder);
            character.MoneyPouch.Returns(pouch);
            var bus = new InMemoryEventBus();
            character.RegisterEventHandler(Arg.Any<EventHappened<WalkAllowEvent>>()).Returns(call => bus.Listen(call.Arg<EventHappened<WalkAllowEvent>>()!));
            character.RegisterEventHandler(Arg.Any<EventHappened<CreatureLocationChangedEvent>>()).Returns(call => bus.Listen(call.Arg<EventHappened<CreatureLocationChangedEvent>>()!));
            character.RegisterEventHandler(Arg.Any<EventHappened<CreatureDestroyedEvent>>()).Returns(call => bus.Listen(call.Arg<EventHappened<CreatureDestroyedEvent>>()!));
            character.UnregisterEventHandler<WalkAllowEvent>(Arg.Any<EventHappened>()).Returns(call => bus.StopListen<WalkAllowEvent>(call.Arg<EventHappened>()!));
            character.UnregisterEventHandler<CreatureLocationChangedEvent>(Arg.Any<EventHappened>())
                .Returns(call => bus.StopListen<CreatureLocationChangedEvent>(call.Arg<EventHappened>()!));
            character.UnregisterEventHandler<CreatureDestroyedEvent>(Arg.Any<EventHappened>()).Returns(call => bus.StopListen<CreatureDestroyedEvent>(call.Arg<EventHappened>()!));
            var movement = Substitute.For<IMovement>();
            character.Movement.Returns(movement);
            movement.When(value => value.Teleport(Arg.Any<ITeleport>())).Do(call =>
            {
                var previous = character.Location;
                character.Location.Returns(call.Arg<ITeleport>()!.Location);
                bus.SendEvent(new CreatureLocationChangedEvent(character, previous));
            });
            _characters.FindByMasterId(id).Returns(character);
            _players[checked((int)id)] = character;
#pragma warning disable CA2012 // NSubstitute consumes the configured ValueTask once when GetSnapshotAsync is called.
            _characters.GetSnapshotAsync(Arg.Any<CancellationToken>()).Returns(_ =>
                new ValueTask<IReadOnlyDictionary<int, ICharacter>>(new Dictionary<int, ICharacter>(_players)));
#pragma warning restore CA2012
            _state.InitializeRevision(id, 0);
            if (coins > 0)
                Give(character, 995, coins);
            return character;
        }

        public void Give(ICharacter character, int id, int count) =>
            Assert.IsTrue(character.Inventory.AddItem(_itemScenario.Builder.Create().WithId(id).WithCount(count).Build()));

        public IReadOnlyList<int> FindFurnitureProducts(ICharacter character, IGameObject target, PlayerOwnedHouseAction action) =>
            Houses.FindFurnitureChoices(character, target, action)
                .Select(recipe => action == InstallFlatpack ? recipe.FlatpackItemId : recipe.PreviewItemId).ToArray();

        public void QueueInstallFlatpack(ICharacter character, IGameObject target, int flatpackItemId)
        {
            var recipe = Houses.FindFurnitureChoices(character, target, InstallFlatpack)
                .FirstOrDefault(candidate => candidate.FlatpackItemId == flatpackItemId);
            Houses.QueueFurnitureChoice(character, target, InstallFlatpack, recipe?.Key ?? new ConstructionFurnitureKey("missing"));
        }

        public void QueueFurnitureAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int previewItemId)
        {
            var key = Definitions.Furniture.FirstOrDefault(recipe => recipe.PreviewItemId == previewItemId)?.Key ?? new ConstructionFurnitureKey("missing");
            Houses.QueueFurnitureChoice(character, target, action, key);
        }

        public void GiveHouseSupply(ICharacter character, int id)
        {
            _itemScenario.DefineItemScript(id, Substitute.For<IItemScript, IHouseSupplyItemScript>());
            Give(character, id, 1);
        }

        public IGameObject Find(ICharacter character, int x, int y, int id) =>
            Maps.FindMapRegion(character.Location.RegionId, character.Location.Dimension)!.FindGameObjects(x, y, 0).Single(obj => obj.Id == id);

        public void MoveNear(ICharacter character, IGameObject target) =>
            character.Location.Returns(Location.Create(target.Location.X - 1, target.Location.Y, 0, target.Location.Dimension));

        public void BuildRoom(ICharacter character, IGameObject target, string key, int rotation)
        {
            var option = Houses.FindRoomOptions(character, target, PlayerOwnedHouseAction.BuildRoom)
                .Single(option => option.RoomKey == key && option.Rotation == rotation);
            Houses.QueueRoomAction(character, target, PlayerOwnedHouseAction.BuildRoom, option);
        }

        public void Acknowledge()
        {
            var receipt = Saves[^1];
            _state.Acknowledge(receipt.MasterId, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        }

        public CharacterDehydrationWorkerService CreateDehydrationWorker() => new(
            NullLogger<CharacterDehydrationWorkerService>.Instance, _services, _characters, Scheduler);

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
            new(15313, 3, 40, 0, 3, ShapeType.Wall, Definition(), true),
            new(15314, 4, 40, 0, 3, ShapeType.Wall, Definition(), true),
            new(15314, 3, 47, 0, 1, ShapeType.Wall, Definition(), true),
            new(15313, 4, 47, 0, 1, ShapeType.Wall, Definition(), true),
            new(15439, 3, 44, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15440, 3, 43, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15410, 2, 60, 0, 2, ShapeType.GroundDefault, Definition(), true),
            new(15411, 5, 60, 0, 1, ShapeType.GroundDefault, Definition(), true),
            new(15412, 4, 59, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15418, 3, 63, 0, 1, ShapeType.ComplexGroundDecoration, Definition(), true),
            .. ParlourDecoration(),
            new(15398, 19, 63, 0, 1, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15399, 23, 62, 0, 2, ShapeType.WallDecorationStraightZOffset, Definition(), true),
            new(15400, 17, 63, 0, 1, ShapeType.WallDecorationStraightZOffset, Definition(), true),
            new(15400, 22, 63, 0, 1, ShapeType.WallDecorationStraightZOffset, Definition(), true),
            new(15401, 16, 62, 0, 3, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15404, 23, 59, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15402, 16, 56, 0, 0, ShapeType.GroundDecoration, Definition(), true),
            new(15403, 22, 56, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15405, 19, 59, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15298, 34, 59, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15299, 34, 61, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15299, 35, 61, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15299, 36, 61, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15299, 37, 61, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15300, 34, 58, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15300, 35, 58, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15300, 36, 58, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15300, 37, 58, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15301, 35, 63, 0, 1, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15302, 32, 58, 0, 0, ShapeType.WallDecorationStraightZOffset, Definition(), true),
            new(15304, 32, 56, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15313, 39, 59, 0, 2, ShapeType.Wall, Definition(), true),
            new(15314, 39, 60, 0, 2, ShapeType.Wall, Definition(), true),
            new(15314, 16, 59, 0, 0, ShapeType.Wall, Definition(), true),
            new(15313, 16, 60, 0, 0, ShapeType.Wall, Definition(), true),
            new(15313, 19, 56, 0, 3, ShapeType.Wall, Definition(), true),
            new(15314, 20, 56, 0, 3, ShapeType.Wall, Definition(), true)
        ], []);

        private static IEnumerable<MapRegionTemplateObject> ParlourDecoration()
        {
            foreach (var (id, x, y, rotation) in new[]
            {
                (15413, 3, 3, 2), (15413, 3, 4, 2), (15413, 4, 3, 2), (15413, 4, 4, 2),
                (15414, 2, 3, 3), (15414, 2, 4, 3), (15414, 3, 2, 2), (15414, 3, 5, 0),
                (15414, 4, 2, 2), (15414, 4, 5, 0), (15414, 5, 3, 1), (15414, 5, 4, 1),
                (15415, 2, 2, 3), (15415, 2, 5, 0), (15415, 5, 2, 2), (15415, 5, 5, 1)
            })
                yield return new(id, x, 56 + y, 0, rotation, ShapeType.GroundDecoration, Definition(), true);

            yield return new(15416, 0, 57, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true);
            yield return new(15416, 7, 57, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true);
            foreach (var (x, y, rotation) in new[] { (0, 2, 0), (0, 5, 0), (2, 0, 3), (2, 7, 1), (5, 0, 3), (5, 7, 1), (7, 2, 2), (7, 5, 2) })
                yield return new(15419, x, 56 + y, 0, rotation, ShapeType.WallDecorationStraightZOffset, Definition(), true);
        }

        private static IGameObjectDefinition Definition()
        {
            var definition = Substitute.For<IGameObjectDefinition>();
            definition.SizeX.Returns(1);
            definition.SizeY.Returns(1);
            return definition;
        }

        public void Dispose()
        {
            Cleanup.Dispose();
            _services.Dispose();
            _itemScenario.Dispose();
        }

        private static ICharacterLogoutService CreateWorkerLogoutService()
        {
            var service = Substitute.For<ICharacterLogoutService>();
            service.IsPendingLogout(Arg.Any<uint>()).Returns(false);
            service.RecoverPendingLogoutsAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
            return service;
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
