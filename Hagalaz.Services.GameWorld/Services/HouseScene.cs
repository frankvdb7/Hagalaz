using System.Linq;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Model.Maps.Regions;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class HouseScene(IMapRegion region, HouseSceneAssets assets, IGameObjectBuilder objects)
{
    private readonly List<FurnitureSlot> _slots = [];
    private readonly Dictionary<(HouseRoomPosition Position, int Side), List<IGameObject>> _clearedDoorways = [];
    private readonly IReadOnlyDictionary<int, IGameObjectDefinition> _definitions = assets.Definitions;
    private readonly Dictionary<int, MapRegionTemplate> _templates = assets.Templates;
    private readonly IHouseRoomTopology topology = assets.Topology;
    private IGameObject? _exit;

    internal IMapRegion Region { get; } = region;
    internal HouseSceneAssets Assets { get; } = assets;
    internal ILocation ExitLocation => _exit!.Location;
    internal bool IsExit(IGameObject target) => ReferenceEquals(target, _exit);

    internal bool ContainsRoom(ILocation location) =>
        location.RegionId == Region.Id && topology.Contains(HouseRoomGeometry.PositionOf(location));

    internal bool CanBuildAtDoor(IGameObject target)
    {
        var position = HouseRoomGeometry.PositionOf(target.Location);
        return topology.IsDoor(target.Id, target.ShapeType) && topology.Contains(position) &&
            !topology.Contains(HouseRoomGeometry.Adjacent(position, target.Rotation));
    }

    internal bool Connects((ConstructionRoomDefinition Recipe, int Rotation) room,
        (ConstructionRoomDefinition Recipe, int Rotation) neighbor, int side) =>
        topology.Connects(room, neighbor, side);

    internal bool IsConnected(PlayerOwnedHousePlan plan) => topology.IsConnected(plan);

    internal IReadOnlySet<HouseRoomPosition> FindRemovableRooms(PlayerOwnedHousePlan plan, HouseRoomPosition occupied) =>
        topology.FindRemovableRooms(plan, occupied);

    internal ConstructionRoomDefinition RoomDefinition(HouseRoomPosition position) => topology.RoomDefinition(position);

    internal FurnitureSlot? FindFurnitureTarget(IGameObject target) => _slots.FirstOrDefault(slot => slot.Contains(target));

    internal void Load(PlayerOwnedHousePlan plan, IReadOnlyDictionary<HouseRoomPosition, HouseScenePreparer.RoomProjection> projections)
    {
        Project(plan, projections);
    }

    private void Project(PlayerOwnedHousePlan plan, IReadOnlyDictionary<HouseRoomPosition, HouseScenePreparer.RoomProjection> projections)
    {
        _slots.Clear();
        _clearedDoorways.Clear();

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
        Region.WriteBlocksByIndex([prepared.Mapping], _templates);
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
        Region.DeleteBlockByIndex(position.X, position.Y, 0, _templates);
    }

    private void CreateSlots(HouseRoomPlacement room, HouseScenePreparer.RoomProjection projection)
    {
        var roomObjects = Region.GetRegionPartByLocalPart(room.Position.X, room.Position.Y, 0).FindAllGameObjects();
        foreach (var placement in projection.Hotspots)
        {
            var hotspot = placement.Hotspot;
            var markers = roomObjects.Where(obj => hotspot.MatchesMarker(obj.Id)).ToArray();
            if (!hotspot.HasAllMarkers(markers.Select(marker => marker.Id)))
                throw new InvalidOperationException($"Room template '{room.RoomKey}' is missing pieces of hotspot '{hotspot.Key}'.");
            var slot = new FurnitureSlot(this, room.Position, hotspot, markers);
            _slots.Add(slot);
            if (placement.Recipe is { } recipe)
                slot.Place(recipe, slot.Prepare(recipe));
        }
    }

    private void ClearConnectedDoorway(HouseRoomPlacement room, ConstructionRoomDefinition definition,
        HouseRoomPlacement neighbor, ConstructionRoomDefinition neighborDefinition, int side)
    {
        if (!Connects((definition, room.Rotation), (neighborDefinition, neighbor.Rotation), side))
            return;

        ClearDoorway(room.Position, side);
        ClearDoorway(neighbor.Position, HouseRoomGeometry.OppositeSide(side));
    }

    private static int ReplacementId(ConstructionFurnitureDefinition recipe, ConstructionHotspotDefinition hotspot, int marker) =>
        marker == hotspot.CornerMarkerId ? recipe.RugCornerObjectId :
        marker == hotspot.PrimaryMarkerId ? recipe.ObjectId : recipe.CompanionObjectId;

    private IGameObject BuildReplacement(IGameObject original, int id) =>
        objects.Create().WithId(id).WithLocation(original.Location).WithRotation(original.Rotation).WithShape(original.ShapeType)
            .WithDefinition(_definitions[id]).Build();

    private IGameObject FindInRoom(HouseRoomPosition position, int id) =>
        Region.GetRegionPartByLocalPart(position.X, position.Y, 0).FindAllGameObjects().Single(obj => obj.Id == id);

    private void ClearDoorway(HouseRoomPosition position, int side)
    {
        for (var half = 0; half < 2; half++)
        {
            var (x, y) = HouseRoomGeometry.DoorPosition(position, side, half);
            var doors = Region.FindGameObjects(x, y, 0)
                .Where(obj => obj.Rotation == side && topology.IsDoor(obj.Id, obj.ShapeType)).ToArray();
            if (!_clearedDoorways.TryGetValue((position, side), out var cleared))
                _clearedDoorways[(position, side)] = cleared = [];
            foreach (var door in doors)
            {
                Region.Remove(door);
                cleared.Add(door);
            }
        }
    }

    private void RestoreDoorway(HouseRoomPosition position, int side)
    {
        if (!_clearedDoorways.Remove((position, side), out var doors))
            return;
        foreach (var door in doors)
            Region.Add(door);
    }

    internal sealed class FurnitureSlot(HouseScene scene, HouseRoomPosition position, ConstructionHotspotDefinition definition, IGameObject[] markers)
    {
        private (ConstructionFurnitureDefinition Recipe, IReadOnlyList<IGameObject> Pieces)? _installed;

        internal HouseRoomPosition Position { get; } = position;
        internal ConstructionHotspotDefinition Definition { get; } = definition;
        internal ConstructionFurnitureDefinition? Recipe => _installed?.Recipe;

        internal bool Contains(IGameObject target) =>
            (_installed?.Pieces ?? markers).Contains(target, ReferenceEqualityComparer.Instance);

        internal IGameObject?[] Prepare(ConstructionFurnitureDefinition recipe) =>
            markers.Select(marker =>
            {
                var id = ReplacementId(recipe, Definition, marker.Id);
                return id == 0 ? null : scene.BuildReplacement(marker, id);
            }).ToArray();

        internal void Place(ConstructionFurnitureDefinition recipe, IGameObject?[] replacements)
        {
            var pieces = new List<IGameObject>(markers.Length);
            for (var index = 0; index < markers.Length; index++)
            {
                if (replacements[index] is not { } piece)
                {
                    scene.Region.Remove(markers[index]);
                    continue;
                }

                scene.Region.Add(piece);
                if (!scene.Region.FindGameObjects(piece.Location.RegionLocalX, piece.Location.RegionLocalY, piece.Location.Z)
                    .Any(candidate => ReferenceEquals(candidate, piece)))
                    throw new InvalidOperationException($"House furniture {piece.Id} could not be placed.");
                pieces.Add(piece);
            }

            _installed = (recipe, pieces);
        }

        internal void Clear()
        {
            if (_installed is { } installed)
                foreach (var piece in installed.Pieces)
                    scene.Region.Remove(piece);
            _installed = null;
        }

        internal void Remove()
        {
            Clear();
            foreach (var marker in markers)
                scene.Region.Add(marker);
        }
    }
}
