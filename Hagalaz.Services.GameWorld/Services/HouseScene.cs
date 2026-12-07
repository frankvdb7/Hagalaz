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

internal sealed class HouseScene(IMapRegion region, IReadOnlyDictionary<int, MapRegionTemplate> templates,
    IReadOnlyDictionary<int, IGameObjectDefinition> definitions, IConstructionCatalog catalog, IGameObjectBuilder objects)
{
    private readonly List<FurnitureSlot> _slots = [];
    private readonly Dictionary<HouseRoomPosition, ConstructionRoomDefinition> _roomDefinitions = [];
    private readonly Dictionary<(HouseRoomPosition Position, int Side), List<IGameObject>> _clearedDoorways = [];
    private readonly IReadOnlyDictionary<int, IGameObjectDefinition> _definitions = definitions;
    private IGameObject? _exit;

    internal IMapRegion Region { get; } = region;
    internal ILocation ExitLocation => _exit!.Location;
    internal bool IsExit(IGameObject target) => ReferenceEquals(target, _exit);

    internal bool ContainsRoom(ILocation location) =>
        location.RegionId == Region.Id && _roomDefinitions.ContainsKey(HouseRoomGeometry.PositionOf(location));

    internal bool CanBuildAtDoor(IGameObject target)
    {
        var position = HouseRoomGeometry.PositionOf(target.Location);
        return HouseRoomGeometry.IsDoor(target.Id, target.ShapeType, catalog.HouseContent) && _roomDefinitions.ContainsKey(position) &&
            !_roomDefinitions.ContainsKey(HouseRoomGeometry.Adjacent(position, target.Rotation));
    }

    internal bool Connects((ConstructionRoomDefinition Recipe, int Rotation) room,
        (ConstructionRoomDefinition Recipe, int Rotation) neighbor, int side) =>
        HouseRoomGeometry.Connects(room, neighbor, side, templates, catalog.HouseContent);

    internal bool IsConnected(PlayerOwnedHousePlan plan) =>
        HouseRoomGeometry.IsConnected(plan, position => _roomDefinitions[position], templates, catalog.HouseContent);

    internal FurnitureSlot? FindFurnitureTarget(IGameObject target) => _slots.FirstOrDefault(slot => slot.Contains(target));

    internal static Dictionary<HouseRoomPosition, RoomProjection> ResolveRooms(PlayerOwnedHousePlan plan, IConstructionCatalog catalog)
    {
        if (plan.Version != PlayerOwnedHousePlan.CurrentVersion || plan.Entrance is not { Floor: 0 } entrance ||
            !plan.Rooms.Any(room => room.Position == entrance && new ConstructionRoomKey(room.RoomKey) == ConstructionRoomKey.Garden && room.Rotation == 0) ||
            plan.Rooms.Any(room => room.Position.Floor != 0))
            throw new InvalidOperationException("The house plan cannot be projected.");

        return plan.Rooms.ToDictionary(room => room.Position, room => ResolveRoom(room, catalog));
    }

    internal static MapRegionPartMapping[] Mappings(PlayerOwnedHousePlan plan,
        IReadOnlyDictionary<HouseRoomPosition, RoomProjection> projections) =>
        plan.Rooms.Select(room => HouseRoomGeometry.Mapping(room, projections[room.Position].Definition)).ToArray();

    internal static void ValidatePlan(PlayerOwnedHousePlan plan, IConstructionCatalog catalog,
        IReadOnlyDictionary<int, MapRegionTemplate> templates, IReadOnlyDictionary<int, IGameObjectDefinition> definitions,
        IReadOnlyDictionary<HouseRoomPosition, RoomProjection> projections)
    {
        if (!HouseRoomGeometry.IsConnected(plan, position => projections[position].Definition, templates, catalog.HouseContent))
            throw new InvalidOperationException("The house plan cannot be projected.");
        foreach (var room in plan.Rooms)
            ValidateRoomPlacement(room, room.Position == plan.Entrance, projections[room.Position], catalog, templates, definitions);
    }

    internal RoomProjection PrepareRoomPlacement(HouseRoomPlacement room, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var projection = ResolveRoom(room, catalog);
        ValidateRoomPlacement(room, false, projection, catalog, templates, _definitions);
        token.ThrowIfCancellationRequested();
        return projection;
    }

    internal void Load(PlayerOwnedHousePlan plan, IReadOnlyDictionary<HouseRoomPosition, RoomProjection> projections)
    {
        Project(plan, projections);
    }

    private static void ValidateRoomPlacement(HouseRoomPlacement room, bool isEntrance, RoomProjection projection, IConstructionCatalog catalog,
        IReadOnlyDictionary<int, MapRegionTemplate> templates, IReadOnlyDictionary<int, IGameObjectDefinition> definitions)
    {
        _ = definitions[catalog.HouseContent.ExitPortalObjectId];
        var source = projection.Definition;
        var regionId = ((source.SourceX >> 3) << 8) | (source.SourceY >> 3);
        var markers = templates[regionId].GetSourceObjects(0, source.SourceX & 7, source.SourceY & 7);
        if (isEntrance && markers.Count(marker => marker.Id == catalog.HouseContent.GardenCentrepieceObjectId) != 1)
            throw new InvalidOperationException("The house entrance template must contain one centrepiece.");

        foreach (var placement in projection.Hotspots)
        {
            var hotspot = placement.Hotspot;
            var roomMarkers = markers.Where(marker => hotspot.MatchesMarker(marker.Id)).ToArray();
            if (!hotspot.HasAllMarkers(roomMarkers.Select(marker => marker.Id)) ||
                roomMarkers.Any(marker => !FitsMappedRoom(marker, room.Rotation)))
                throw new InvalidOperationException($"Room template '{room.RoomKey}' is missing pieces of hotspot '{hotspot.Key}'.");

            if (placement.Recipe is not { } recipe)
                continue;

            foreach (var id in roomMarkers.Select(marker => ReplacementId(recipe, hotspot, marker.Id)).Where(id => id > 0))
                _ = definitions[id];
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

    private void Project(PlayerOwnedHousePlan plan, IReadOnlyDictionary<HouseRoomPosition, RoomProjection> projections)
    {
        _roomDefinitions.Clear();
        _slots.Clear();
        _clearedDoorways.Clear();
        foreach (var (position, projection) in projections)
            _roomDefinitions.Add(position, projection.Definition);

        var centre = FindInRoom(plan.Entrance!.Value, catalog.HouseContent.GardenCentrepieceObjectId);
        _exit = BuildReplacement(centre, catalog.HouseContent.ExitPortalObjectId);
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

                ClearConnectedDoorway(room, _roomDefinitions[room.Position],
                    plan.Rooms.Single(candidate => candidate.Position == destination), neighbor.Definition, side);
            }
        }
    }

    internal void AddRoom(PlayerOwnedHousePlan plan, HouseRoomPlacement room, RoomProjection projection)
    {
        Region.WriteBlocksByIndex([HouseRoomGeometry.Mapping(room, projection.Definition)], templates);
        _roomDefinitions.Add(room.Position, projection.Definition);
        CreateSlots(room, projection);

        for (var side = 0; side < 4; side++)
        {
            var neighborPosition = HouseRoomGeometry.Adjacent(room.Position, side);
            var neighbor = plan.Rooms.SingleOrDefault(candidate => candidate.Position == neighborPosition);
            if (neighbor is null)
                continue;

            ClearConnectedDoorway(room, projection.Definition, neighbor, _roomDefinitions[neighbor.Position], side);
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

        _roomDefinitions.Remove(position);
        Region.DeleteBlockByIndex(position.X, position.Y, 0, templates);
    }

    private void CreateSlots(HouseRoomPlacement room, RoomProjection projection)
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

    private static RoomProjection ResolveRoom(HouseRoomPlacement room, IConstructionCatalog catalog)
    {
        var definition = catalog.Rooms.SingleOrDefault(recipe => recipe.Key == new ConstructionRoomKey(room.RoomKey));
        if (definition is null)
            throw new InvalidOperationException($"Room '{room.RoomKey}' contains an invalid furniture placement.");

        var hotspots = new List<HotspotProjection>();
        foreach (var hotspot in catalog.Hotspots.Where(candidate => candidate.RoomKey == definition.Key))
        {
            var furnishing = room.Furnishings.SingleOrDefault(placed => placed.HotspotKey == hotspot.Key);
            var recipe = furnishing is null ? null : catalog.Furniture.SingleOrDefault(candidate =>
                candidate.Key == new ConstructionFurnitureKey(furnishing.RecipeKey));
            if (furnishing is not null && (furnishing.Portal is not null || recipe?.HotspotGroup != hotspot.FurnitureGroup))
                throw new InvalidOperationException($"Room '{room.RoomKey}' contains an invalid furniture placement.");
            hotspots.Add(new HotspotProjection(hotspot, recipe));
        }

        if (room.Furnishings.Any(furnishing => hotspots.All(placement => placement.Hotspot.Key != furnishing.HotspotKey)))
            throw new InvalidOperationException($"Room '{room.RoomKey}' contains an invalid furniture placement.");

        return new RoomProjection(definition, hotspots);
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
                .Where(obj => obj.Rotation == side && HouseRoomGeometry.IsDoor(obj.Id, obj.ShapeType, catalog.HouseContent)).ToArray();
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

    internal sealed record RoomProjection(ConstructionRoomDefinition Definition, IReadOnlyList<HotspotProjection> Hotspots);

    internal sealed record HotspotProjection(ConstructionHotspotDefinition Hotspot, ConstructionFurnitureDefinition? Recipe);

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
