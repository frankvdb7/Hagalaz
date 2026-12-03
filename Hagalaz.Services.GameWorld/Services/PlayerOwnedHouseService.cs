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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class PlayerOwnedHouseService(
    MapRegionService maps,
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
    private static readonly ILocation ReturnTile = Location.Create(2953, 3224, 0);
    private static readonly (string Key, int HotspotId)[] ChairSlots =
    [
        ("ChairWest", 15410),
        ("ChairNorthEast", 15411),
        ("ChairEast", 15412),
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

        if (!visit.BuildingMode || click != GameObjectClickType.Option5Click)
            return null;

        var tile = TileOf(target.Location);
        if (HouseRoomGeometry.IsDoor(target.Id, target.ShapeType))
            return visit.Rooms.Contains(tile) && !visit.Rooms.Contains(HouseRoomGeometry.Adjacent(tile, target.Rotation)) ? BuildRoom : null;

        var parlour = plan.Rooms.FirstOrDefault(room => room.Tile == tile && room.RoomKey == "Parlour");
        var slot = FindChairSlot(visit, target);
        if (parlour is null || slot.Key is null)
            return null;

        var furnishing = parlour.Furnishings.FirstOrDefault(entry => entry.HotspotKey == slot.Key);
        if (furnishing is null)
            return ReferenceEquals(visit.ChairHotspots[slot], target) ? BuildChair : null;

        return catalog.Chairs.Any(chair => chair.Key == furnishing.RecipeKey && chair.ObjectId == target.Id) ? RemoveChair : null;
    }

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

    internal ILocation? SnapshotReturnTile(ICharacter character) =>
        _visits.TryGetValue(character, out var visit) && character.Location.Dimension == visit.Region.BaseLocation.Dimension
            ? ReturnTile : null;

    internal void Release(ICharacter character)
    {
        if (!_visits.Remove(character, out var visit))
            return;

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
        var click = action is BuildRoom or BuildChair or RemoveChair ? GameObjectClickType.Option5Click : GameObjectClickType.Option1Click;
        if (FindAction(character, target, click) != (action switch { EnterBuildingMode => Enter, RemoveRoom => Leave, _ => action }))
            return;

        if (action is BuildRoom or RemoveRoom && (roomOption is null || !FindRoomOptions(character, target, action).Contains(roomOption)))
            return;

        if (action == Leave)
        {
            _visits[character].Leaving = true;
            character.Movement.Teleport(Teleport.Create(ReturnTile));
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

            var chair = action == BuildChair ? catalog.Chairs.FirstOrDefault(recipe => recipe.PreviewItemId == previewItemId) : null;
            if (action == BuildChair && chair is null)
                return;

            var owner = (IPlayerOwnedHouseOwner)character;
            var plan = owner.HousePlan!;
            _visits.TryGetValue(character, out var active);
            var slot = active is null ? default : FindChairSlot(active, target);
            var selectedTile = roomOption is null ? default : new HouseRoomTile(roomOption.X, roomOption.Y, 0);
            var recipe = action == BuildRoom ? Room(roomOption!.RoomKey) : null;
            var next = action switch
            {
                BuyHouse => PlayerOwnedHousePlan.FromCompactLayout(PlayerOwnedHouseLayout.Garden),
                BuildRoom => plan with { Rooms = plan.Rooms.Add(new HouseRoomPlacement(selectedTile, recipe!.Key, (byte)roomOption!.Rotation, [])) },
                RemoveRoom => plan with { Rooms = plan.Rooms.Remove(plan.Rooms.Single(room => room.Tile == selectedTile)) },
                BuildChair or RemoveChair => ChangeChair(plan, slot, chair),
                _ => throw new InvalidOperationException($"Unexpected housing action {action}.")
            };
            if (!TryApplyConstruction(character, action, next, chair, recipe))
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

            active.Generation++;
            switch (action)
            {
                case BuildRoom:
                case RemoveRoom:
                    foreach (var furniture in active.Furniture.Values)
                        active.Region.Remove(furniture);
                    active.Region.Remove(active.Exit!);
                    if (action == RemoveRoom)
                        active.Region.DeleteBlockByIndex(selectedTile.X, selectedTile.Y, 0, active.Templates);
                    active.Region.WriteBlocksByIndex(Mappings(next), active.Templates);
                    Project(active, next);
                    if (action == RemoveRoom && TileOf(character.Location) == selectedTile)
                        MoveToEntrance(character, active);
                    character.UpdateMap(true);
                    break;
                case BuildChair:
                    PlaceChair(active, slot, chair!);
                    break;
                case RemoveChair:
                    active.Region.Remove(target);
                    active.Furniture.Remove(slot);
                    active.Region.Add(active.ChairHotspots[slot]);
                    break;
            }
        }
        finally
        {
            _pending.Remove(character);
        }
    }

    private bool TryApplyConstruction(ICharacter character, PlayerOwnedHouseAction action, PlayerOwnedHousePlan next,
        ConstructionChairDefinition? chair, ConstructionRoomDefinition? room)
    {
        void ApplyLayout() => ((IPlayerOwnedHouseOwner)character).HousePlan = next;

        switch (action)
        {
            case BuyHouse:
                return construction.TryBuyHouse(character, ApplyLayout);
            case BuildRoom:
                return construction.TryBuildRoom(character, room!, ApplyLayout);
            case BuildChair:
                return construction.TryBuildChair(character, chair!, ApplyLayout);
            case RemoveRoom:
            case RemoveChair:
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
        var definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
            .FindGameObjectDefinitionsByIdsAsync([ExitPortal, .. catalog.Chairs.Select(chair => chair.ObjectId)], token);
        if (!IsCurrent(character, target) || !maps.TryCreateDimension(out var dimension))
            return;

        var destination = Location.Create(15360, 15360, 0, dimension.Id);
        IMapRegion? region = null;
        try
        {
            var result = await maps.CreateMappedRegionAsync(dimension, destination,
                Mappings(plan), token);
            region = result.Region;
            if (!IsCurrent(character, target) || !HouseRoomGeometry.IsConnected(plan, catalog.Rooms, result.Templates))
                return;

            var visit = new Visit(region, result.Templates, definitions, buildingMode);
            Project(visit, plan);

            _visits.Add(character, visit);
            visit.WalkHandler = character.RegisterEventHandler(new EventHappened<WalkAllowEvent>(walk =>
            {
                if (!_visits.TryGetValue(character, out var current) || !ReferenceEquals(current, visit))
                    return false;
                var location = walk.TargetLocation;
                return location.RegionId != visit.Region.Id || !visit.Rooms.Contains(TileOf(location));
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
            room.Furnishings.All(furnishing => room.RoomKey == "Parlour" && furnishing.Portal is null &&
                ChairSlots.Any(slot => slot.Key == furnishing.HotspotKey) && catalog.Chairs.Any(chair => chair.Key == furnishing.RecipeKey)));

    private bool CanRemove(PlayerOwnedHousePlan plan, HouseRoomPlacement room, ICharacter character, Visit visit) =>
        room.Tile != plan.Entrance && room.Tile != TileOf(character.Location) &&
        HouseRoomGeometry.IsConnected(plan with { Rooms = plan.Rooms.Remove(room) }, catalog.Rooms, visit.Templates);

    private ConstructionRoomDefinition Room(string key) => catalog.Rooms.Single(room => room.Key == key);

    private MapRegionPartMapping[] Mappings(PlayerOwnedHousePlan plan) =>
        plan.Rooms.Select(room => HouseRoomGeometry.Mapping(room, Room(room.RoomKey))).ToArray();

    private static HouseRoomTile TileOf(ILocation tile) => new(tile.RegionLocalX >> 3, tile.RegionLocalY >> 3, tile.Z);

    private static (HouseRoomTile Tile, string Key) FindChairSlot(Visit visit, IGameObject target) =>
        visit.ChairHotspots.FirstOrDefault(entry => entry.Value.Location.X == target.Location.X &&
            entry.Value.Location.Y == target.Location.Y && entry.Value.Location.Z == target.Location.Z).Key;

    private void Project(Visit visit, PlayerOwnedHousePlan plan)
    {
        var entrance = plan.Entrance!.Value;
        var region = visit.Region;
        visit.Rooms.Clear();
        visit.ChairHotspots.Clear();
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

            if (room.RoomKey != "Parlour")
                continue;

            foreach (var (key, hotspotId) in ChairSlots)
                visit.ChairHotspots.Add((room.Tile, key), FindInRoom(region, room.Tile, hotspotId));
            foreach (var furnishing in room.Furnishings)
                PlaceChair(visit, (room.Tile, furnishing.HotspotKey), catalog.Chairs.Single(chair => chair.Key == furnishing.RecipeKey));
        }
    }

    private void PlaceChair(Visit visit, (HouseRoomTile Tile, string Key) slot, ConstructionChairDefinition chair)
    {
        var replacement = BuildReplacement(visit.ChairHotspots[slot], chair.ObjectId, visit.Definitions[chair.ObjectId]);
        visit.Region.Add(replacement);
        visit.Furniture.Add(slot, replacement);
    }

    private static PlayerOwnedHousePlan ChangeChair(PlayerOwnedHousePlan plan, (HouseRoomTile Tile, string Key) slot, ConstructionChairDefinition? chair)
    {
        var parlour = plan.Rooms.Single(room => room.Tile == slot.Tile);
        var furnishings = chair is null
            ? parlour.Furnishings.Remove(parlour.Furnishings.Single(furnishing => furnishing.HotspotKey == slot.Key))
            : parlour.Furnishings.Add(new HouseFurnishing(slot.Key, chair.Key));
        return plan with { Rooms = plan.Rooms.Replace(parlour, parlour with { Furnishings = furnishings }) };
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

    private sealed record Visit(IMapRegion Region, IReadOnlyDictionary<int, MapRegionTemplate> Templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> Definitions, bool BuildingMode)
    {
        public Dictionary<(HouseRoomTile Tile, string Key), IGameObject> ChairHotspots { get; } = new();
        public Dictionary<(HouseRoomTile Tile, string Key), IGameObject> Furniture { get; } = new();
        public HashSet<HouseRoomTile> Rooms { get; } = new();
        public IGameObject? Exit { get; set; }
        public int Generation { get; set; }
        public bool Leaving { get; set; }
        public EventHappened? WalkHandler { get; set; }
        public EventHappened? LocationHandler { get; set; }
        public EventHappened? DestroyHandler { get; set; }
    }
}
