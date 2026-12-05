using Hagalaz.Characters.Messages.Model;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Model.Maps.Regions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class PlayerOwnedHouseService(
    MapRegionService maps,
    MapRegionBackgroundService regionCleanup,
    IGameObjectBuilder objects,
    IConstructionSkillService construction,
    IConstructionCatalog catalog,
    ICharacterStore characters,
    CharacterLogoutState logouts,
    CharacterPersistenceState snapshots,
    IServiceScopeFactory scopeFactory,
    IRsTaskService scheduler,
    ILogger<PlayerOwnedHouseService> logger) : IPlayerOwnedHouseService
{
    private const int EntrancePortal = 15478, ExitPortal = 13405, GardenCentre = 15361;
    private const int ParlourRugCentre = 15413, ParlourRugEdge = 15414, ParlourRugCorner = 15415;
    private static readonly ILocation ReturnTile = Location.Create(2953, 3224, 0);
    private static readonly (string Room, string Key, int HotspotId, string Group, int CompanionHotspotId)[] FurnitureSlots =
    [
        ("Parlour", "ChairWest", 15410, "Chair", 0),
        ("Parlour", "ChairNorthEast", 15411, "Chair", 0),
        ("Parlour", "ChairEast", 15412, "Chair", 0),
        ("Parlour", "Fireplace", 15418, "Fireplace", 0),
        ("Parlour", "Rug", ParlourRugCentre, "Rug", ParlourRugEdge),
        ("Parlour", "Bookcase", 15416, "Bookcase", 0),
        ("Parlour", "Curtains", 15419, "Curtain", 0),
        ("Workshop", "Workbench", 15439, "Workbench", 15440),
        ("Kitchen", "Stove", 15398, "KitchenStove", 0),
        ("Kitchen", "Basket", 15402, "KitchenBasket", 0),
        ("Kitchen", "Larder", 15403, "KitchenLarder", 0),
        ("Kitchen", "Table", 15405, "KitchenTable", 0),
        ("Kitchen", "Shelf", 15399, "KitchenShelf", 15400),
        ("Kitchen", "Barrel", 15401, "KitchenBarrel", 0),
        ("Kitchen", "Sink", 15404, "KitchenSink", 0),
        ("DiningRoom", "Table", 15298, "DiningTable", 0),
        ("DiningRoom", "BenchNorth", 15299, "DiningBench", 0),
        ("DiningRoom", "BenchSouth", 15300, "DiningBench", 0),
        ("DiningRoom", "Fireplace", 15301, "Fireplace", 0),
        ("DiningRoom", "Curtains", 15302, "Curtain", 0),
        ("DiningRoom", "BellPull", 15304, "BellPull", 0),
        ("Bedroom", "Fireplace", 15267, "Fireplace", 0),
    ];
    private readonly Dictionary<ICharacter, Visit> _visits = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<ICharacter> _pending = new(ReferenceEqualityComparer.Instance);

    public PlayerOwnedHouseAction? FindAction(ICharacter character, IGameObject target, GameObjectClickType click)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } || !IsCurrent(character, target))
            return null;

        var (x, y, z, dimension) = (target.Location.X, target.Location.Y, target.Location.Z, target.Location.Dimension);
        if (target.Id == EntrancePortal && (x, y, z, dimension) == (2951, 3222, 0, 0) && click == GameObjectClickType.Option1Click)
            return plan.Entrance is null ? BuyHouse : Enter;

        if (!_visits.TryGetValue(character, out var visit) || visit.Region.BaseLocation.Dimension != dimension ||
            visit.Region.Id != target.Location.RegionId || visit.Leaving)
            return null;

        if (ReferenceEquals(target, visit.Exit) && click == GameObjectClickType.Option1Click)
            return Leave;

        var slot = FindFurnitureSlot(visit, target);
        var isPlaced = slot.Key is not null && visit.Furniture.TryGetValue(slot, out var placed) && placed.Any(piece => ReferenceEquals(piece, target));
        if (isPlaced && click == GameObjectClickType.Option1Click &&
            catalog.Furniture.Any(recipe => recipe.ObjectId == target.Id && recipe.FlatpackLevelLimit > 0))
            return MakeFlatpack;

        if (!visit.BuildingMode)
            return null;

        var tile = TileOf(target.Location);
        if (click == GameObjectClickType.Option5Click && HouseRoomGeometry.IsDoor(target.Id, target.ShapeType))
            return visit.Rooms.Contains(tile) && !visit.Rooms.Contains(HouseRoomGeometry.Adjacent(tile, target.Rotation)) ? BuildRoom : null;

        if (slot.Key is null)
            return null;

        if (isPlaced)
            return click switch
            {
                GameObjectClickType.Option5Click => RemoveFurniture,
                GameObjectClickType.Option4Click when FurnitureChoices(plan, slot).Any() => UpgradeFurniture,
                _ => null
            };

        return click == GameObjectClickType.Option5Click && visit.FurnitureHotspots[slot].Any(piece => ReferenceEquals(piece, target)) ? BuildFurniture : null;
    }

    public IReadOnlyList<int> FindFurnitureProducts(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action is not (BuildFurniture or UpgradeFurniture or MakeFlatpack) || FindAction(character, target, ActionClick(action)) != action ||
            character is not IPlayerOwnedHouseOwner { HousePlan: { } plan })
            return [];

        var slot = FindFurnitureSlot(_visits[character], target);
        var recipes = action == MakeFlatpack ? FlatpackProducts(target) : FurnitureChoices(plan, slot);
        return recipes.Select(recipe => recipe.PreviewItemId).ToArray();
    }

    private IEnumerable<ConstructionFurnitureDefinition> FlatpackProducts(IGameObject workbench)
    {
        var limit = catalog.Furniture.Single(recipe => recipe.ObjectId == workbench.Id).FlatpackLevelLimit;
        return catalog.Furniture.Where(recipe => recipe.FlatpackItemId != 0 && recipe.RequiredLevel <= limit);
    }

    private IEnumerable<ConstructionFurnitureDefinition> FurnitureChoices(PlayerOwnedHousePlan plan, (HouseRoomTile Tile, string Key) slot)
    {
        var room = plan.Rooms.Single(room => room.Tile == slot.Tile);
        var group = FurnitureSlots.Single(entry => entry.Room == room.RoomKey && entry.Key == slot.Key).Group;
        var installed = room.Furnishings.FirstOrDefault(entry => entry.HotspotKey == slot.Key);
        return catalog.Furniture.Where(recipe => recipe.HotspotGroup == group && recipe.PredecessorKey == installed?.RecipeKey);
    }

    private static GameObjectClickType ActionClick(PlayerOwnedHouseAction action) => action switch
    {
        BuildRoom or BuildFurniture or RemoveFurniture or InstallFlatpack => GameObjectClickType.Option5Click,
        UpgradeFurniture => GameObjectClickType.Option4Click,
        _ => GameObjectClickType.Option1Click
    };

    public void Confirm(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int? previewItemId = null) =>
        scheduler.Schedule(new RsAsyncTask(token => ExecuteAsync(character, target, action, previewItemId, null, token)));

    public void ConfirmRoom(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseRoomOption option) =>
        scheduler.Schedule(new RsAsyncTask(token => ExecuteAsync(character, target, action, null, option, token)));

    public IReadOnlyList<HouseRoomOption> FindRoomOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        var click = action == BuildRoom ? GameObjectClickType.Option5Click : GameObjectClickType.Option1Click;
        if (!_visits.TryGetValue(character, out var visit) || !visit.BuildingMode || _pending.Contains(character) ||
            FindAction(character, target, click) != (action == RemoveRoom ? Leave : action) ||
            character is not IPlayerOwnedHouseOwner { HousePlan: { } plan })
            return [];

        if (action == RemoveRoom)
            return plan.Rooms.Where(room => CanRemove(plan, room, character, visit))
                .Select(room => new HouseRoomOption(room.RoomKey, room.Tile.X, room.Tile.Y, room.Rotation, visit.Generation)).ToArray();
        if (action != BuildRoom)
            return [];

        var tile = TileOf(target.Location);
        var destination = HouseRoomGeometry.Adjacent(tile, target.Rotation);
        var source = plan.Rooms.Single(room => room.Tile == tile);
        if (destination.Floor != 0 || !construction.CanAddRoom(character, destination.X, destination.Y, plan.Rooms.Length) ||
            !HouseRoomGeometry.HasDoor(Room(source.RoomKey), source.Rotation, target.Rotation, visit.Templates))
            return [];

        var opposite = (target.Rotation + 2) & 3;
        return catalog.Rooms.SelectMany(recipe => Enumerable.Range(0, 4)
                .Where(rotation => HouseRoomGeometry.HasDoor(recipe, rotation, opposite, visit.Templates))
                .Select(rotation => new HouseRoomOption(recipe.Key, destination.X, destination.Y, rotation, visit.Generation)))
            .ToArray();
    }

    public bool IsInHouse(ICharacter character) =>
        _visits.TryGetValue(character, out var visit) && !visit.Leaving && !logouts.IsPending(character) &&
        character.Location.Dimension == visit.Region.BaseLocation.Dimension && character.Location.RegionId == visit.Region.Id;

    public ConstructionFurnitureDefinition? FindInstalledFurniture(ICharacter character, IGameObject target)
    {
        if (!IsInHouse(character) || !IsCurrent(character, target))
            return null;

        var visit = _visits[character];
        var slot = FindFurnitureSlot(visit, target);
        if (slot.Key is null || !visit.Furniture.TryGetValue(slot, out var pieces) || !pieces.Any(piece => ReferenceEquals(piece, target)))
            return null;

        return catalog.Furniture.FirstOrDefault(recipe => recipe.ObjectId == target.Id || recipe.CompanionObjectId == target.Id ||
            recipe.RugCornerObjectId == target.Id);
    }

    internal ILocation? SnapshotReturnTile(ICharacter character) =>
        _visits.TryGetValue(character, out var visit) && character.Location.Dimension == visit.Region.BaseLocation.Dimension
            ? ReturnTile : null;

    internal void Release(ICharacter character)
    {
        if (!_visits.Remove(character, out var visit))
            return;

        regionCleanup.ReclaimWhenVacant(visit.Dimension);

        var supplies = character.Inventory.Items.Where(item => item?.ItemScript.IsHouseSupply == true).ToArray();
        foreach (var item in supplies)
            character.Inventory.TryRemoveItemExact(item!, character.Inventory.Items.GetInstanceSlot(item!));

        if (visit.WalkHandler is { } walkHandler)
            character.UnregisterEventHandler<WalkAllowEvent>(walkHandler);
        if (visit.LocationHandler is { } locationHandler)
            character.UnregisterEventHandler<CreatureLocationChangedEvent>(locationHandler);
        if (visit.DestroyHandler is { } destroyHandler)
            character.UnregisterEventHandler<CreatureDestroyedEvent>(destroyHandler);
    }

    private bool IsCurrent(ICharacter character, IGameObject target) =>
        ReferenceEquals(characters.FindByMasterId(character.MasterId), character) && !logouts.IsPending(character) &&
        character.Location.Dimension == target.Location.Dimension && character.Location.Z == target.Location.Z &&
        character.Location.WithinDistance(target.Location, target.Id == EntrancePortal ? 6 : 3) &&
        maps.FindMapRegion(target.Location.RegionId, target.Location.Dimension) is { State: MapRegionState.Ready } region &&
        region.FindGameObjects(target.Location.RegionLocalX, target.Location.RegionLocalY, target.Location.Z).Any(obj => ReferenceEquals(obj, target));

    private async Task ExecuteAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int? previewItemId,
        HouseRoomOption? roomOption, CancellationToken token)
    {
        var click = ActionClick(action);
        if (FindAction(character, target, click) != (action switch { EnterBuildingMode => Enter, RemoveRoom => Leave, InstallFlatpack => BuildFurniture, _ => action }))
            return;

        if (action is BuildRoom or RemoveRoom && (roomOption is null || !FindRoomOptions(character, target, action).Contains(roomOption)))
            return;

        if (action == Leave)
        {
            CloseVisit(character, _visits[character]);
            return;
        }

        if (!_pending.Add(character))
            return;

        try
        {
            if (action is Enter or EnterBuildingMode)
            {
                if (!_visits.ContainsKey(character))
                    await EnterAsync(character, target, action == EnterBuildingMode, token);
                return;
            }

            var owner = (IPlayerOwnedHouseOwner)character;
            var plan = owner.HousePlan!;
            _visits.TryGetValue(character, out var active);
            var slot = active is null ? default : FindFurnitureSlot(active, target);
            if (action == MakeFlatpack)
            {
                var product = FlatpackProducts(target).FirstOrDefault(recipe => recipe.PreviewItemId == previewItemId);
                if (product is null)
                    return;
                if (construction.TryMakeFlatpack(character, product))
                    await SaveChangeAsync(character, token);
                else
                    character.SendChatMessage("You don't meet the requirements to make that flatpack.");
                return;
            }

            ConstructionFurnitureDefinition? furniture = null;
            if (action is BuildFurniture or UpgradeFurniture or InstallFlatpack)
            {
                furniture = FurnitureChoices(plan, slot).FirstOrDefault(recipe => action == InstallFlatpack
                    ? recipe.FlatpackItemId != 0 && recipe.FlatpackItemId == previewItemId
                    : recipe.PreviewItemId == previewItemId);
                if (furniture is null)
                    return;
            }

            var selectedTile = roomOption is null ? default : new HouseRoomTile(roomOption.X, roomOption.Y, 0);
            var recipe = action == BuildRoom ? Room(roomOption!.RoomKey) : null;
            var next = action switch
            {
                BuyHouse => PlayerOwnedHousePlan.Starter,
                BuildRoom => plan with { Rooms = plan.Rooms.Add(new HouseRoomPlacement(selectedTile, recipe!.Key, (byte)roomOption!.Rotation, [])) },
                RemoveRoom => plan with { Rooms = plan.Rooms.Remove(plan.Rooms.Single(room => room.Tile == selectedTile)) },
                BuildFurniture or UpgradeFurniture or InstallFlatpack or RemoveFurniture => ChangeFurniture(plan, slot, furniture),
                _ => throw new InvalidOperationException($"Unexpected housing action {action}.")
            };
            IGameObject?[]? prepared = null;
            try
            {
                if (active is not null)
                {
                    ValidateProjection(next, active.Templates, active.Definitions);
                    if (furniture is not null)
                        prepared = PrepareFurniture(active, slot, furniture);
                }
                else if (action == BuyHouse)
                {
                    var templates = await maps.LoadMappedRegionTemplatesAsync(Mappings(next), token);
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
                        .FindGameObjectDefinitionsByIdsAsync([ExitPortal], token);
                    token.ThrowIfCancellationRequested();
                    if (!IsCurrent(character, target))
                        return;
                    ValidateProjection(next, templates, definitions);
                }
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Rejected unbuildable house plan for {MasterId}", character.MasterId);
                character.SendChatMessage("That construction cannot be placed in your house.");
                return;
            }

            if (!TryApplyConstruction(character, action, next, furniture, recipe))
            {
                character.SendChatMessage("You don't meet the requirements for that construction.");
                return;
            }

            await SaveChangeAsync(character, token);
            if (action == BuyHouse)
            {
                if (ReferenceEquals(characters.FindByMasterId(character.MasterId), character) && !logouts.IsPending(character))
                    character.SendChatMessage("You bought a house. Use the portal to enter.");
                return;
            }

            if (active is null || active.Leaving || !_visits.TryGetValue(character, out var current) || !ReferenceEquals(active, current) ||
                !maps.IsCurrentMapRegion(active.Region.Id, active.Region.BaseLocation.Dimension, active.Region))
                return;

            try
            {
                PublishConstruction(character, active, action, next, selectedTile, slot, prepared);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "House projection failed after saving construction for {MasterId}", character.MasterId);
                CloseVisit(character, active);
                character.SendChatMessage("Your construction was saved. Re-enter your house to reload it.");
            }
        }
        finally
        {
            _pending.Remove(character);
        }
    }

    private void PublishConstruction(ICharacter character, Visit active, PlayerOwnedHouseAction action, PlayerOwnedHousePlan next,
        HouseRoomTile selectedTile, (HouseRoomTile Tile, string Key) slot, IGameObject?[]? prepared)
    {
        active.Generation++;
        switch (action)
        {
            case BuildRoom:
            case RemoveRoom:
                foreach (var placed in active.Furniture.Values.SelectMany(pieces => pieces))
                    active.Region.Remove(placed);
                active.Region.Remove(active.Exit!);
                if (action == RemoveRoom)
                    active.Region.DeleteBlockByIndex(selectedTile.X, selectedTile.Y, 0, active.Templates);
                active.Region.WriteBlocksByIndex(Mappings(next), active.Templates);
                Project(active, next);
                if (action == RemoveRoom && TileOf(character.Location) == selectedTile)
                    MoveToEntrance(character, active);
                character.UpdateMap(true);
                break;
            case BuildFurniture:
            case UpgradeFurniture:
            case InstallFlatpack:
                PlaceFurniture(active, slot, prepared!);
                break;
            case RemoveFurniture:
                foreach (var piece in active.Furniture[slot])
                    active.Region.Remove(piece);
                active.Furniture.Remove(slot);
                foreach (var hotspot in active.FurnitureHotspots[slot])
                    active.Region.Add(hotspot);
                break;
        }
    }

    private static void CloseVisit(ICharacter character, Visit visit)
    {
        visit.Leaving = true;
        character.Movement.Teleport(Teleport.Create(ReturnTile));
    }

    private bool TryApplyConstruction(ICharacter character, PlayerOwnedHouseAction action, PlayerOwnedHousePlan next,
        ConstructionFurnitureDefinition? furniture, ConstructionRoomDefinition? room)
    {
        void ApplyLayout() => ((IPlayerOwnedHouseOwner)character).HousePlan = next;

        switch (action)
        {
            case BuyHouse:
                return construction.TryBuyHouse(character, ApplyLayout);
            case BuildRoom:
                return construction.TryBuildRoom(character, room!, ApplyLayout);
            case BuildFurniture:
                case UpgradeFurniture:
                return construction.TryBuildFurniture(character, furniture!, ApplyLayout);
            case InstallFlatpack:
                return construction.TryInstallFlatpack(character, furniture!, ApplyLayout);
            case RemoveRoom:
            case RemoveFurniture:
                ApplyLayout();
                return true;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown construction mutation.");
        }
    }

    private async Task SaveChangeAsync(ICharacter character, CancellationToken token)
    {
        var committed = snapshots.WaitForNextCommitAsync(character.MasterId, character.Session.SessionGeneration);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var snapshot = scope.ServiceProvider.GetRequiredService<ICharacterDehydrationService>().Dehydrate(character) with
            {
                SnapshotRevision = snapshots.NextRevision(character.MasterId)
            };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            await scope.ServiceProvider.GetRequiredService<ICharacterPersistenceService>()
                .PersistAsync(character.MasterId, snapshot, force: true, timeout.Token);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Immediate housing snapshot handoff failed for {MasterId}; the normal snapshot path will retry", character.MasterId);
        }

        await committed.WaitAsync(token);
    }

    private async Task EnterAsync(ICharacter character, IGameObject target, bool buildingMode, CancellationToken token)
    {
        var plan = ((IPlayerOwnedHouseOwner)character).HousePlan!;
        if (!CanDisplay(plan))
        {
            character.SendChatMessage("This world can't open that house layout yet.");
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        int[] objectIds = [ExitPortal, .. catalog.Furniture.Select(recipe => recipe.ObjectId),
            .. catalog.Furniture.Where(recipe => recipe.CompanionObjectId > 0).Select(recipe => recipe.CompanionObjectId),
            .. catalog.Furniture.Where(recipe => recipe.RugCornerObjectId > 0).Select(recipe => recipe.RugCornerObjectId)];
        var definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
            .FindGameObjectDefinitionsByIdsAsync(objectIds, token);
        if (!IsCurrent(character, target))
            return;
        if (!maps.TryCreateDimension(out var dimension))
        {
            character.SendChatMessage("No house instances are available right now. Please try again shortly.");
            return;
        }

        var destination = Location.Create(15360, 15360, 0, dimension.Id);
        IMapRegion? region = null;
        try
        {
            var result = await maps.CreateMappedRegionAsync(dimension, destination,
                Mappings(plan), token);
            region = result.Region;
            if (!IsCurrent(character, target) || !HouseRoomGeometry.IsConnected(plan, catalog.Rooms, result.Templates))
                return;

            var visit = new Visit(dimension, region, result.Templates, definitions, buildingMode);
            ValidateProjection(plan, visit.Templates, visit.Definitions);
            Project(visit, plan);

            _visits.Add(character, visit);
            visit.WalkHandler = character.RegisterEventHandler(new EventHappened<WalkAllowEvent>(walk =>
            {
                if (!_visits.TryGetValue(character, out var current) || !ReferenceEquals(current, visit))
                    return false;
                var location = walk.TargetLocation;
                return visit.Leaving || location.RegionId != visit.Region.Id || !visit.Rooms.Contains(TileOf(location));
            }));
            visit.LocationHandler = character.RegisterEventHandler(new EventHappened<CreatureLocationChangedEvent>(change =>
            {
                if (change.OldLocation?.Dimension == dimension.Id && character.Location.Dimension != dimension.Id)
                    Release(character);
                return false;
            }));
            visit.DestroyHandler = character.RegisterEventHandler(new EventHappened<CreatureDestroyedEvent>(_ =>
            {
                Release(character);
                return false;
            }));
            MoveToEntrance(character, visit);
            region = null;
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogError(exception, "Could not project the house for {MasterId}", character.MasterId);
            character.SendChatMessage("This world can't open that house layout right now.");
        }
        finally
        {
            if (region is not null)
            {
                Release(character);
                maps.DiscardDynamicRegion(destination, region);
            }
            maps.TryRemoveEmptyDimension(dimension);
        }
    }

    private bool CanDisplay(PlayerOwnedHousePlan plan) =>
        plan.Version == PlayerOwnedHousePlan.CurrentVersion && plan.Entrance is { Floor: 0 } entrance &&
        plan.Rooms.Any(room => room.Tile == entrance && room.RoomKey == "Garden" && room.Rotation == 0) &&
        plan.Rooms.All(room => room.Tile.Floor == 0 && catalog.Rooms.Any(recipe => recipe.Key == room.RoomKey) &&
            room.Furnishings.All(furnishing => furnishing.Portal is null &&
                FurnitureSlots.Any(slot => slot.Room == room.RoomKey && slot.Key == furnishing.HotspotKey &&
                    catalog.Furniture.Any(recipe => recipe.HotspotGroup == slot.Group && recipe.Key == furnishing.RecipeKey))));

    private bool CanRemove(PlayerOwnedHousePlan plan, HouseRoomPlacement room, ICharacter character, Visit visit) =>
        room.Tile != plan.Entrance && room.Tile != TileOf(character.Location) &&
        HouseRoomGeometry.IsConnected(plan with { Rooms = plan.Rooms.Remove(room) }, catalog.Rooms, visit.Templates);

    private ConstructionRoomDefinition Room(string key) => catalog.Rooms.Single(room => room.Key == key);

    private MapRegionPartMapping[] Mappings(PlayerOwnedHousePlan plan) =>
        plan.Rooms.Select(room => HouseRoomGeometry.Mapping(room, Room(room.RoomKey))).ToArray();

    private static HouseRoomTile TileOf(ILocation tile) => new(tile.RegionLocalX >> 3, tile.RegionLocalY >> 3, tile.Z);

    private static (HouseRoomTile Tile, string Key) FindFurnitureSlot(Visit visit, IGameObject target) =>
        visit.FurnitureHotspots.FirstOrDefault(entry => entry.Value.Any(piece => ReferenceEquals(piece, target)) ||
            (visit.Furniture.TryGetValue(entry.Key, out var placed) && placed.Any(piece => ReferenceEquals(piece, target)))).Key;

    private void ValidateProjection(PlayerOwnedHousePlan plan, IReadOnlyDictionary<int, MapRegionTemplate> templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> definitions)
    {
        if (!CanDisplay(plan) || !HouseRoomGeometry.IsConnected(plan, catalog.Rooms, templates))
            throw new InvalidOperationException("The house plan cannot be projected.");

        _ = definitions[ExitPortal];
        foreach (var room in plan.Rooms)
        {
            var source = Room(room.RoomKey);
            var regionId = ((source.SourceX >> 3) << 8) | (source.SourceY >> 3);
            var markers = templates[regionId].GetSourceObjects(0, source.SourceX & 7, source.SourceY & 7);
            if (room.Tile == plan.Entrance && markers.Count(marker => marker.Id == GardenCentre) != 1)
                throw new InvalidOperationException("The house entrance template must contain one centrepiece.");

            foreach (var (_, key, hotspotId, _, companionId) in FurnitureSlots.Where(slot => slot.Room == room.RoomKey))
            {
                var roomMarkers = markers.Where(marker => IsHotspotPiece(marker.Id, hotspotId, companionId)).ToArray();
                if (!roomMarkers.Any(marker => marker.Id == hotspotId) ||
                    (companionId != 0 && !roomMarkers.Any(marker => marker.Id == companionId)) ||
                    (hotspotId == ParlourRugCentre && !roomMarkers.Any(marker => marker.Id == ParlourRugCorner)) ||
                    roomMarkers.Any(marker => !FitsMappedRoom(marker, room.Rotation)))
                    throw new InvalidOperationException($"Room template '{room.RoomKey}' is missing pieces of hotspot {hotspotId}.");

                if (room.Furnishings.FirstOrDefault(furnishing => furnishing.HotspotKey == key) is not { } placed)
                    continue;

                var recipe = catalog.Furniture.Single(recipe => recipe.Key == placed.RecipeKey);
                foreach (var marker in roomMarkers)
                {
                    var id = ReplacementId(recipe, hotspotId, marker.Id);
                    if (id > 0)
                        _ = definitions[id];
                }
            }
        }
    }

    private static bool FitsMappedRoom(MapRegionTemplateObject marker, int rotation)
    {
        var x = MapRegion.CalculateObjectRotationDelta(marker.Definition.SizeX, marker.Definition.SizeY, marker.Rotation,
            marker.LocalX & 7, marker.LocalY & 7, rotation, false);
        var y = MapRegion.CalculateObjectRotationDelta(marker.Definition.SizeX, marker.Definition.SizeY, marker.Rotation,
            marker.LocalX & 7, marker.LocalY & 7, rotation, true);
        return x is >= 0 and < 8 && y is >= 0 and < 8;
    }

    private static bool IsHotspotPiece(int candidate, int hotspot, int companion) =>
        candidate == hotspot || (companion != 0 && candidate == companion) ||
        (hotspot == ParlourRugCentre && candidate == ParlourRugCorner);

    private void Project(Visit visit, PlayerOwnedHousePlan plan)
    {
        var entrance = plan.Entrance!.Value;
        var region = visit.Region;
        visit.Rooms.Clear();
        visit.FurnitureHotspots.Clear();
        visit.Furniture.Clear();
        var byTile = plan.Rooms.ToDictionary(room => room.Tile);
        visit.Rooms.UnionWith(byTile.Keys);

        var centre = FindInRoom(region, entrance, GardenCentre);
        visit.Exit = BuildReplacement(centre, ExitPortal, visit.Definitions[ExitPortal]);
        region.Add(visit.Exit);
        foreach (var room in plan.Rooms)
        {
            for (var side = 1; side <= 2; side++)
            {
                var opposite = (side + 2) & 3;
                var destination = HouseRoomGeometry.Adjacent(room.Tile, side);
                if (byTile.TryGetValue(destination, out var neighbor) &&
                    HouseRoomGeometry.HasDoor(Room(room.RoomKey), room.Rotation, side, visit.Templates) &&
                    HouseRoomGeometry.HasDoor(Room(neighbor.RoomKey), neighbor.Rotation, opposite, visit.Templates))
                {
                    ClearDoorway(region, room.Tile, side);
                    ClearDoorway(region, destination, opposite);
                }
            }

            var roomObjects = region.GetRegionPartByLocalPart(room.Tile.X, room.Tile.Y, 0).FindAllGameObjects();
            foreach (var (_, key, hotspotId, _, companionId) in FurnitureSlots.Where(slot => slot.Room == room.RoomKey))
            {
                var hotspots = roomObjects.Where(obj => IsHotspotPiece(obj.Id, hotspotId, companionId))
                    .OrderBy(obj => obj.Id != hotspotId).ToArray();
                if (hotspots.Length == 0 || hotspots[0].Id != hotspotId)
                    throw new InvalidOperationException($"Room template '{room.RoomKey}' is missing hotspot {hotspotId}.");
                visit.FurnitureHotspots.Add((room.Tile, key), hotspots);
            }
            foreach (var furnishing in room.Furnishings)
            {
                var slot = (room.Tile, furnishing.HotspotKey);
                var recipe = catalog.Furniture.Single(recipe => recipe.Key == furnishing.RecipeKey);
                PlaceFurniture(visit, slot, PrepareFurniture(visit, slot, recipe));
            }
        }
    }

    private static int ReplacementId(ConstructionFurnitureDefinition recipe, int primaryMarker, int marker) =>
        marker == ParlourRugCorner ? recipe.RugCornerObjectId :
        marker == primaryMarker ? recipe.ObjectId : recipe.CompanionObjectId;

    private IGameObject?[] PrepareFurniture(Visit visit, (HouseRoomTile Tile, string Key) slot, ConstructionFurnitureDefinition recipe)
    {
        var hotspots = visit.FurnitureHotspots[slot];
        return hotspots.Select(hotspot =>
        {
            var id = ReplacementId(recipe, hotspots[0].Id, hotspot.Id);
            return id == 0 ? null : BuildReplacement(hotspot, id, visit.Definitions[id]);
        }).ToArray();
    }

    private static void PlaceFurniture(Visit visit, (HouseRoomTile Tile, string Key) slot, IGameObject?[] replacements)
    {
        var hotspots = visit.FurnitureHotspots[slot];
        var pieces = new List<IGameObject>(hotspots.Length);
        for (var index = 0; index < hotspots.Length; index++)
        {
            if (replacements[index] is not { } piece)
            {
                visit.Region.Remove(hotspots[index]);
                continue;
            }

            visit.Region.Add(piece);
            if (!visit.Region.FindGameObjects(piece.Location.RegionLocalX, piece.Location.RegionLocalY, piece.Location.Z)
                .Any(candidate => ReferenceEquals(candidate, piece)))
                throw new InvalidOperationException($"House furniture {piece.Id} could not be placed.");
            pieces.Add(piece);
        }

        visit.Furniture[slot] = pieces;
    }

    private static PlayerOwnedHousePlan ChangeFurniture(PlayerOwnedHousePlan plan, (HouseRoomTile Tile, string Key) slot,
        ConstructionFurnitureDefinition? recipe)
    {
        var room = plan.Rooms.Single(room => room.Tile == slot.Tile);
        var previous = room.Furnishings.FirstOrDefault(furnishing => furnishing.HotspotKey == slot.Key);
        var furnishings = previous is null ? room.Furnishings : room.Furnishings.Remove(previous);
        if (recipe is not null)
            furnishings = furnishings.Add(new HouseFurnishing(slot.Key, recipe.Key));
        return plan with { Rooms = plan.Rooms.Replace(room, room with { Furnishings = furnishings }) };
    }

    private IGameObject BuildReplacement(IGameObject original, int id, IGameObjectDefinition definition) =>
        objects.Create().WithId(id).WithLocation(original.Location).WithRotation(original.Rotation).WithShape(original.ShapeType)
            .WithDefinition(definition).Build();

    private static IGameObject FindInRoom(IMapRegion region, HouseRoomTile tile, int id) =>
        region.GetRegionPartByLocalPart(tile.X, tile.Y, 0).FindAllGameObjects().Single(obj => obj.Id == id);

    private static void ClearDoorway(IMapRegion region, HouseRoomTile tile, int side)
    {
        for (var half = 0; half < 2; half++)
        {
            var (x, y) = HouseRoomGeometry.DoorPosition(tile, side, half);
            foreach (var door in region.FindGameObjects(x, y, 0).Where(obj => obj.Rotation == side && HouseRoomGeometry.IsDoor(obj.Id, obj.ShapeType)).ToArray())
                region.Remove(door);
        }
    }

    private static void MoveToEntrance(ICharacter character, Visit visit)
    {
        var exit = visit.Exit!.Location;
        character.Movement.Teleport(Teleport.Create(Location.Create(exit.X - 1, exit.Y, exit.Z, exit.Dimension)));
    }

    private sealed record Visit(IDimension Dimension, IMapRegion Region, IReadOnlyDictionary<int, MapRegionTemplate> Templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> Definitions, bool BuildingMode)
    {
        public Dictionary<(HouseRoomTile Tile, string Key), IGameObject[]> FurnitureHotspots { get; } = new();
        public Dictionary<(HouseRoomTile Tile, string Key), List<IGameObject>> Furniture { get; } = new();
        public HashSet<HouseRoomTile> Rooms { get; } = new();
        public IGameObject? Exit { get; set; }
        public int Generation { get; set; }
        public bool Leaving { get; set; }
        public EventHappened? WalkHandler { get; set; }
        public EventHappened? LocationHandler { get; set; }
        public EventHappened? DestroyHandler { get; set; }
    }
}
