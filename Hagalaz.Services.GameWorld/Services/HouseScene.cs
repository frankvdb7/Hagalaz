using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Model.Maps.Regions;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class HouseScene(IMapRegion region, HouseSceneAssets assets, IGameObjectBuilder objects, MapRegionService maps, IDimension dimension)
{
    private readonly List<FurnitureSlot> _slots = [];
    private readonly Dictionary<(HouseRoomPosition Position, int Side), List<IGameObject>> _clearedDoorways = [];
    private readonly IReadOnlyDictionary<int, IGameObjectDefinition> _definitions = assets.Definitions;
    private readonly IReadOnlyDictionary<int, MapRegionTemplate> _templates = assets.Templates;
    private readonly IHouseRoomTopology topology = assets.Topology;
    private IGameObject? _exit;
    private IMapRegion? _basement;

    internal IMapRegion Region { get; } = region;
    internal ILocation ExitLocation => _exit!.Location;
    internal bool IsExit(IGameObject target) => ReferenceEquals(target, _exit) ||
        (target.Id == assets.HouseContent.ExitPortalObjectId && FindFurnitureTarget(target)?.Recipe?.ObjectId == target.Id);

    internal IMapRegion? RegionAt(ILocation location) => location.Dimension != dimension.Id ? null :
        location.RegionId == Region.Id ? Region :
        location.RegionId == _basement?.Id ? _basement : null;

    internal bool ContainsRoom(ILocation location) =>
        RegionAt(location) is not null && topology.Contains(PositionOf(location));

    internal HouseRoomPosition PositionOf(ILocation location) => new(location.RegionLocalX >> 3, location.RegionLocalY >> 3,
        location.RegionId == _basement?.Id ? HouseRoomGeometry.Basement : location.Z);

    private IMapRegion RegionFor(HouseRoomPosition position) => position.Floor == HouseRoomGeometry.Basement ? _basement! : Region;

    private IMapRegion CreateBasement(IReadOnlyList<MapRegionPartMapping> mappings, CancellationToken token) =>
        // Keep the basement outside the surface map viewport while sharing the house dimension.
        maps.CreateMappedRegion(dimension, Region.BaseLocation.Translate(256, 0, 0), mappings, _templates, token);

    internal void DiscardBasement()
    {
        if (_basement is { } basement)
            maps.DiscardDynamicRegion(basement.BaseLocation, basement);
    }

    internal bool CanBuildAtDoor(IGameObject target)
    {
        var position = PositionOf(target.Location);
        return topology.IsDoor(target.Id, target.ShapeType) && topology.Contains(position) &&
            !topology.Contains(HouseRoomGeometry.Adjacent(position, target.Rotation));
    }

    internal bool Connects((ConstructionRoomDefinition Recipe, int Rotation) room,
        (ConstructionRoomDefinition Recipe, int Rotation) neighbor, int side, int floor) =>
        topology.Connects(room, neighbor, side, floor);

    internal IReadOnlySet<HouseRoomPosition> FindRemovableRooms(PlayerOwnedHousePlan plan, HouseRoomPosition occupied) =>
        topology.FindRemovableRooms(plan, occupied);

    internal bool CanRemoveRoom(PlayerOwnedHousePlan plan, HouseRoomPosition candidate, HouseRoomPosition occupied) =>
        topology.CanRemoveRoom(plan, candidate, occupied);

    internal ConstructionRoomDefinition RoomDefinition(HouseRoomPosition position) => topology.RoomDefinition(position);

    internal PreparedHouseRoom PrepareRoomPlacement(HouseScenePreparer preparer, HouseRoomPlacement room) =>
        preparer.PrepareRoomPlacement(assets, room);

    internal FurnitureSlot? FindFurnitureTarget(IGameObject target) => _slots.FirstOrDefault(slot => slot.Contains(target));

    internal IEnumerable<FurnitureSlot> FindInstalledPortalFrames(HouseRoomPosition position) =>
        _slots.Where(slot => slot.Position == position && slot.Recipe?.HotspotGroup == ConstructionFurnitureGroup.PortalFrame);

    internal IGameObject? FindOppositeStaircase(IGameObject target, HouseStairDirection direction = HouseStairDirection.Automatic)
    {
        if (FindFurnitureTarget(target) is not { VerticalAccess: not null } source)
            return null;

        var floor = source.Position.Floor;
        return direction switch
        {
            HouseStairDirection.Up => FindLinkedStaircase(source, floor + 1),
            HouseStairDirection.Down => FindLinkedStaircase(source, floor - 1),
            HouseStairDirection.Automatic => FindLinkedStaircase(source, floor + 1) ?? FindLinkedStaircase(source, floor - 1),
            _ => null
        };
    }

    private IGameObject? FindLinkedStaircase(FurnitureSlot source, int floor)
    {
        var position = source.Position with { Floor = floor };
        var other = _slots.SingleOrDefault(slot => slot.Position == position && slot.VerticalAccess is not null);
        if (other is null)
            return null;

        var (ground, adjacent) = source.Position.Floor == 0 ? (source, other) : (other, source);
        return HouseRoomGeometry.StaircasesMatch(ground.Recipe!, ground.Descends, adjacent.Recipe!, adjacent.Position.Floor)
            ? other.VerticalAccess : null;
    }

    internal bool IsConnectedStaircase(IGameObject target) => FindOppositeStaircase(target) is not null;

    internal ConstructionFurnitureDefinition? FindTrapdoor(HouseRoomPosition position) =>
        _slots.SingleOrDefault(slot => slot.Position == position && slot.Recipe?.Content.OublietteLadderObjectId > 0)?.Recipe;

    internal FurnitureSlot? FindEmptyOublietteLadder(HouseRoomPosition position) =>
        _slots.SingleOrDefault(slot => slot.Position == position && slot.Definition.Key == "Ladder" && slot.Recipe is null);

    internal bool? IsTelescopeBlocked(IGameObject telescope)
    {
        var slot = FindFurnitureTarget(telescope);
        if (slot?.Recipe?.HotspotGroup != ConstructionFurnitureGroup.StudyTelescope)
            return null;

        // The telescope sits on the outer edge of the rotated Study.
        var side = (telescope.Location.RegionLocalX % 8, telescope.Location.RegionLocalY % 8) switch
        {
            (0, _) => 0,
            (_, 7) => 1,
            (7, _) => 2,
            _ => 3
        };
        var adjacent = HouseRoomGeometry.Adjacent(slot.Position, side);
        return topology.Contains(adjacent) && topology.RoomDefinition(adjacent).Key.Value is not ("Garden" or "FormalGarden");
    }

    internal double FindChapelOfferingMultiplier(IGameObject altar)
    {
        var slot = FindFurnitureTarget(altar);
        if (slot?.Recipe?.HotspotGroup != ConstructionFurnitureGroup.ChapelAltar)
            return 0;

        var litBurners = _slots.Where(candidate => candidate.Position == slot.Position).Sum(candidate => candidate.CountLitIncenseBurners());
        return slot.Recipe.Content.PrayerOfferingMultiplier + 0.5 * litBurners;
    }

    internal void Load(PlayerOwnedHousePlan plan, PreparedHouseScene prepared, CancellationToken token)
    {
        if (prepared.BasementMappings.Length > 0)
            _basement = CreateBasement(prepared.BasementMappings, token);
        var projections = prepared.Projections;
        var centre = FindInRoom(plan.Entrance!.Value, assets.HouseContent.GardenCentrepieceObjectId);
        _exit = BuildReplacement(centre, assets.HouseContent.ExitPortalObjectId);
        Region.Add(_exit);
        foreach (var room in plan.Rooms)
        {
            var projection = projections[room.Position];
            CreateSlots(room, projection);
        }

        foreach (var room in plan.Rooms)
        {
            for (var side = 1; side <= 2; side++)
            {
                var destination = HouseRoomGeometry.Adjacent(room.Position, side);
                if (!projections.TryGetValue(destination, out var neighbor))
                    continue;

                ClearConnectedDoorway(room, topology.RoomDefinition(room.Position),
                    plan.Rooms.Single(candidate => candidate.Position == destination), neighbor.Definition, side);
            }
        }
    }

    internal void AddRoom(PlayerOwnedHousePlan plan, HouseRoomPlacement room, PreparedHouseRoom prepared)
    {
        var projection = prepared.Projection;
        if (room.Position.Floor == HouseRoomGeometry.Basement && _basement is null)
            _basement = CreateBasement([prepared.Mapping], CancellationToken.None);
        else
            RegionForMutation(room.Position).WriteBlocksByIndex([prepared.Mapping], _templates);
        topology.Add(room.Position, projection.Definition);
        CreateSlots(room, projection);

        for (var side = 0; side < 4; side++)
        {
            var neighborPosition = HouseRoomGeometry.Adjacent(room.Position, side);
            var neighbor = plan.Rooms.SingleOrDefault(candidate => candidate.Position == neighborPosition);
            if (neighbor is null)
                continue;

            ClearConnectedDoorway(room, projection.Definition, neighbor, topology.RoomDefinition(neighbor.Position), side);
        }
    }

    internal void RemoveRoom(HouseRoomPosition position)
    {
        var roomRegion = RegionForMutation(position);
        foreach (var slot in _slots.Where(slot => slot.Position == position).ToArray())
        {
            slot.Clear();
            _slots.Remove(slot);
        }

        for (var side = 0; side < 4; side++)
        {
            var neighbor = HouseRoomGeometry.Adjacent(position, side);
            RestoreDoorway(neighbor, HouseRoomGeometry.OppositeSide(side));
            _clearedDoorways.Remove((position, side));
        }

        topology.Remove(position);
        roomRegion.DeleteBlockByIndex(position.X, position.Y, HouseRoomGeometry.MapPlane(position.Floor), _templates);
    }

    private IMapRegion RegionForMutation(HouseRoomPosition position)
    {
        var roomRegion = RegionFor(position);
        if (!maps.TryResumeMapRegion(roomRegion))
            throw new InvalidOperationException("The house room region is no longer available.");
        return roomRegion;
    }

    private void CreateSlots(HouseRoomPlacement room, HouseScenePreparer.RoomProjection projection)
    {
        var roomRegion = RegionFor(room.Position);
        var roomObjects = roomRegion.GetRegionPartByLocalPart(room.Position.X, room.Position.Y,
            HouseRoomGeometry.MapPlane(room.Position.Floor)).FindAllGameObjects();
        foreach (var placement in projection.Hotspots)
        {
            var hotspot = placement.Hotspot;
            var markers = roomObjects.Where(obj => hotspot.MatchesMarker(obj.Id)).ToArray();
            if (!hotspot.HasAllMarkers(markers.Select(marker => marker.Id)))
                throw new InvalidOperationException($"Room template '{room.RoomKey}' is missing pieces of hotspot '{hotspot.Key}'.");
            var slot = new FurnitureSlot(this, roomRegion, room.Position, hotspot, markers)
            {
                Portal = placement.Portal,
                StoredItemIds = placement.StoredItemIds
            };
            _slots.Add(slot);
            if (placement.Recipe is { } recipe)
                slot.Place(recipe, slot.Prepare(recipe, placement.Descends), placement.Descends);
        }
    }

    private void ClearConnectedDoorway(HouseRoomPlacement room, ConstructionRoomDefinition definition,
        HouseRoomPlacement neighbor, ConstructionRoomDefinition neighborDefinition, int side)
    {
        if (!Connects((definition, room.Rotation), (neighborDefinition, neighbor.Rotation), side, room.Position.Floor))
            return;

        ClearDoorway(room.Position, side);
        ClearDoorway(neighbor.Position, HouseRoomGeometry.OppositeSide(side));
    }

    private IGameObject BuildReplacement(IGameObject original, int id) =>
        objects.Create().WithId(id).WithLocation(original.Location).WithRotation(original.Rotation).WithShape(original.ShapeType)
            .WithDefinition(_definitions[id]).Build();

    private IGameObject FindInRoom(HouseRoomPosition position, int id) =>
        Region.GetRegionPartByLocalPart(position.X, position.Y, 0).FindAllGameObjects().Single(obj => obj.Id == id);

    private void ClearDoorway(HouseRoomPosition position, int side)
    {
        var roomRegion = RegionFor(position);
        for (var half = 0; half < 2; half++)
        {
            var (x, y) = HouseRoomGeometry.DoorPosition(position, side, half);
            var doors = roomRegion.FindGameObjects(x, y, HouseRoomGeometry.MapPlane(position.Floor))
                .Where(obj => obj.Rotation == side && topology.IsDoor(obj.Id, obj.ShapeType)).ToArray();
            if (!_clearedDoorways.TryGetValue((position, side), out var cleared))
                _clearedDoorways[(position, side)] = cleared = [];
            foreach (var door in doors)
            {
                roomRegion.Remove(door);
                cleared.Add(door);
            }
        }
    }

    private void RestoreDoorway(HouseRoomPosition position, int side)
    {
        if (!_clearedDoorways.Remove((position, side), out var doors))
            return;
        foreach (var door in doors)
            RegionFor(position).Add(door);
    }

    internal sealed class FurnitureSlot(HouseScene scene, IMapRegion roomRegion, HouseRoomPosition position, ConstructionHotspotDefinition definition, IGameObject[] markers)
    {
        private (ConstructionFurnitureDefinition Recipe, IReadOnlyList<IGameObject> Pieces, bool Descends)? _installed;

        internal HouseRoomPosition Position { get; } = position;
        internal ConstructionHotspotDefinition Definition { get; } = definition;
        internal ConstructionFurnitureDefinition? Recipe => _installed?.Recipe;
        internal HousePortalDestination? Portal { get; set; }
        internal ImmutableArray<int> StoredItemIds { get; set; } = [];
        internal IGameObject PortalFrame => _installed!.Value.Pieces.Single();
        internal bool Descends => _installed?.Descends == true;
        internal IGameObject? VerticalAccess => _installed is { } installed &&
            (installed.Recipe.Content.DownstairsObjectId > 0 || installed.Recipe.Content.IsDungeonEntrance ||
             installed.Recipe.Content.OublietteLadderObjectId > 0)
            ? installed.Pieces.Single() : null;

        internal bool Contains(IGameObject target) =>
            (_installed?.Pieces ?? markers).Contains(target, ReferenceEqualityComparer.Instance);

        internal int CountLitIncenseBurners() =>
            _installed is { } installed && installed.Recipe.Content.BurnsIncense
                ? installed.Pieces.Count(piece => piece.Id == installed.Recipe.Content.LitObjectId)
                : 0;

        internal IGameObject?[] Prepare(ConstructionFurnitureDefinition recipe, bool descends, HousePortalDestination? portal = null) =>
            markers.Select(marker =>
            {
                var id = recipe.PlacedObjectIdFor(Definition, marker.Id, Position.Floor, descends, portal ?? Portal);
                return id == 0 ? null : scene.BuildReplacement(marker, id);
            }).ToArray();

        internal void Place(ConstructionFurnitureDefinition recipe, IGameObject?[] replacements, bool descends)
        {
            if (Position.Floor == HouseRoomGeometry.Basement && recipe.Content.OublietteLadderObjectId > 0)
                scene.RegionForMutation(Position);

            var pieces = new List<IGameObject>(markers.Length);
            for (var index = 0; index < markers.Length; index++)
            {
                if (replacements[index] is not { } piece)
                {
                    roomRegion.Remove(markers[index]);
                    continue;
                }

                roomRegion.Add(piece);
                if (!roomRegion.FindGameObjects(piece.Location.RegionLocalX, piece.Location.RegionLocalY, piece.Location.Z)
                    .Any(candidate => ReferenceEquals(candidate, piece)))
                    throw new InvalidOperationException($"House furniture {piece.Id} could not be placed.");
                pieces.Add(piece);
            }

            _installed = (recipe, pieces, descends);
        }

        internal void Clear()
        {
            if (_installed is { } installed)
                foreach (var piece in installed.Pieces)
                    roomRegion.Remove(piece);
            _installed = null;
        }

        internal void Remove()
        {
            Clear();
            foreach (var marker in markers)
                roomRegion.Add(marker);
        }
    }
}
