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
    private readonly HashSet<HouseRoomPosition> _rooms = [];
    private readonly Dictionary<(HouseRoomPosition Position, int Side), List<IGameObject>> _clearedDoorways = [];
    private readonly IReadOnlyDictionary<int, IGameObjectDefinition> _definitions = definitions;
    private IGameObject? _exit;

    internal IMapRegion Region { get; } = region;
    internal ILocation ExitLocation => _exit!.Location;
    internal bool IsExit(IGameObject target) => ReferenceEquals(target, _exit);

    internal bool ContainsRoom(ILocation location) =>
        location.RegionId == Region.Id && _rooms.Contains(HouseRoomGeometry.PositionOf(location));

    internal bool CanBuildAtDoor(IGameObject target)
    {
        var position = HouseRoomGeometry.PositionOf(target.Location);
        return HouseRoomGeometry.IsDoor(target.Id, target.ShapeType, catalog.HouseContent) && _rooms.Contains(position) &&
            !_rooms.Contains(HouseRoomGeometry.Adjacent(position, target.Rotation));
    }

    internal bool Connects((ConstructionRoomDefinition Recipe, int Rotation) room,
        (ConstructionRoomDefinition Recipe, int Rotation) neighbor, int side) =>
        HouseRoomGeometry.Connects(room, neighbor, side, templates, catalog.HouseContent);

    internal bool IsConnected(PlayerOwnedHousePlan plan) => HouseRoomGeometry.IsConnected(plan, catalog.Rooms, templates, catalog.HouseContent);

    internal FurnitureSlot? FindFurnitureTarget(IGameObject target) => _slots.FirstOrDefault(slot => slot.Contains(target));

    internal static MapRegionPartMapping[] Mappings(PlayerOwnedHousePlan plan, IConstructionCatalog catalog) =>
        plan.Rooms.Select(room => HouseRoomGeometry.Mapping(room,
            catalog.Rooms.Single(recipe => recipe.Key == new ConstructionRoomKey(room.RoomKey)))).ToArray();

    internal static bool CanDisplay(PlayerOwnedHousePlan plan, IConstructionCatalog catalog) =>
        plan.Version == PlayerOwnedHousePlan.CurrentVersion && plan.Entrance is { Floor: 0 } entrance &&
        plan.Rooms.Any(room => room.Position == entrance && new ConstructionRoomKey(room.RoomKey) == ConstructionRoomKey.Garden && room.Rotation == 0) &&
        plan.Rooms.All(room => room.Position.Floor == 0 && catalog.Rooms.Any(recipe => recipe.Key == new ConstructionRoomKey(room.RoomKey)) &&
            room.Furnishings.All(furnishing => furnishing.Portal is null &&
                catalog.Hotspots.Any(slot => slot.RoomKey == new ConstructionRoomKey(room.RoomKey) && slot.Key == furnishing.HotspotKey &&
                    catalog.Furniture.Any(recipe => recipe.HotspotGroup == slot.FurnitureGroup &&
                        recipe.Key == new ConstructionFurnitureKey(furnishing.RecipeKey)))));

    internal static void ValidatePlan(PlayerOwnedHousePlan plan, IConstructionCatalog catalog,
        IReadOnlyDictionary<int, MapRegionTemplate> templates, IReadOnlyDictionary<int, IGameObjectDefinition> definitions)
    {
        if (!CanDisplay(plan, catalog) || !HouseRoomGeometry.IsConnected(plan, catalog.Rooms, templates, catalog.HouseContent))
            throw new InvalidOperationException("The house plan cannot be projected.");
        foreach (var room in plan.Rooms)
            ValidateRoomPlacement(room, room.Position == plan.Entrance, catalog, templates, definitions);
    }

    internal Exception? ValidateRoomPlacement(HouseRoomPlacement room, CancellationToken token)
    {
        try
        {
            ValidateRoomPlacement(room, false, catalog, templates, _definitions);
            return null;
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            return exception;
        }
    }

    internal void Load(PlayerOwnedHousePlan plan)
    {
        Project(plan);
    }

    internal void ApplyRoomChange(PlayerOwnedHousePlan plan, HouseRoomPlacement? addedRoom, HouseRoomPosition? removedRoom)
    {
        if (removedRoom is { } position)
            RemoveRoom(position);
        if (addedRoom is { } room)
            AddRoom(plan, room);
    }

    private static void ValidateRoomPlacement(HouseRoomPlacement room, bool isEntrance, IConstructionCatalog catalog,
        IReadOnlyDictionary<int, MapRegionTemplate> templates, IReadOnlyDictionary<int, IGameObjectDefinition> definitions)
    {
        _ = definitions[catalog.HouseContent.ExitPortalObjectId];
        var projection = ResolveRoom(room, catalog);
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

    private void Project(PlayerOwnedHousePlan plan)
    {
        _rooms.Clear();
        _slots.Clear();
        _clearedDoorways.Clear();
        var projections = plan.Rooms.ToDictionary(room => room.Position, room => ResolveRoom(room, catalog));
        _rooms.UnionWith(projections.Keys);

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
                if (!projections.TryGetValue(destination, out var neighbor) ||
                !Connects((projections[room.Position].Definition, room.Rotation),
                        (neighbor.Definition, neighbor.Rotation), side))
                    continue;

                ClearDoorway(room.Position, side);
                ClearDoorway(destination, HouseRoomGeometry.OppositeSide(side));
            }
        }
    }

    private void AddRoom(PlayerOwnedHousePlan plan, HouseRoomPlacement room)
    {
        var definition = catalog.Rooms.Single(recipe => recipe.Key == new ConstructionRoomKey(room.RoomKey));
        Region.WriteBlocksByIndex([HouseRoomGeometry.Mapping(room, definition)], templates);
        _rooms.Add(room.Position);
        CreateSlots(room, ResolveRoom(room, definition, catalog));

        for (var side = 0; side < 4; side++)
        {
            var neighborPosition = HouseRoomGeometry.Adjacent(room.Position, side);
            var neighbor = plan.Rooms.SingleOrDefault(candidate => candidate.Position == neighborPosition);
            if (neighbor is null)
                continue;

            var neighborDefinition = catalog.Rooms.Single(candidate => candidate.Key == new ConstructionRoomKey(neighbor.RoomKey));
            if (!Connects((definition, room.Rotation), (neighborDefinition, neighbor.Rotation), side))
                continue;

            ClearDoorway(room.Position, side);
            ClearDoorway(neighborPosition, HouseRoomGeometry.OppositeSide(side));
        }
    }

    private void RemoveRoom(HouseRoomPosition position)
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

        _rooms.Remove(position);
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
        var definition = catalog.Rooms.Single(recipe => recipe.Key == new ConstructionRoomKey(room.RoomKey));
        return ResolveRoom(room, definition, catalog);
    }

    private static RoomProjection ResolveRoom(HouseRoomPlacement room, ConstructionRoomDefinition definition, IConstructionCatalog catalog)
    {
        var hotspots = catalog.Hotspots.Where(hotspot => hotspot.RoomKey == definition.Key).Select(hotspot =>
        {
            var furnishing = room.Furnishings.FirstOrDefault(placed => placed.HotspotKey == hotspot.Key);
            var recipe = furnishing is null ? null : catalog.Furniture.Single(candidate => candidate.Key == new ConstructionFurnitureKey(furnishing.RecipeKey));
            return new HotspotProjection(hotspot, recipe);
        }).ToArray();
        return new RoomProjection(definition, room.Rotation, hotspots);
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

    private sealed record RoomProjection(ConstructionRoomDefinition Definition, int Rotation, IReadOnlyList<HotspotProjection> Hotspots);

    private sealed record HotspotProjection(ConstructionHotspotDefinition Hotspot, ConstructionFurnitureDefinition? Recipe);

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
