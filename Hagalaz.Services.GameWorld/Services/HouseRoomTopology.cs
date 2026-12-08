using System.Linq;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Services.GameWorld.Services;

internal interface IHouseRoomTopology
{
    bool Contains(HouseRoomPosition position);

    bool IsDoor(int id, ShapeType shape);

    bool Connects((ConstructionRoomDefinition Recipe, int Rotation) room,
        (ConstructionRoomDefinition Recipe, int Rotation) neighbor, int side);

    bool IsConnected(PlayerOwnedHousePlan plan);

    IReadOnlySet<HouseRoomPosition> FindRemovableRooms(PlayerOwnedHousePlan plan, HouseRoomPosition occupied);

    bool CanRemoveRoom(PlayerOwnedHousePlan plan, HouseRoomPosition candidate, HouseRoomPosition occupied);

    ConstructionRoomDefinition RoomDefinition(HouseRoomPosition position);

    void Add(HouseRoomPosition position, ConstructionRoomDefinition definition);

    void Remove(HouseRoomPosition position);
}

internal sealed class HouseRoomTopology(IReadOnlyDictionary<int, MapRegionTemplate> templates, ConstructionHouseContent content,
    Dictionary<HouseRoomPosition, ConstructionRoomDefinition> rooms) : IHouseRoomTopology
{
    public bool Contains(HouseRoomPosition position) => rooms.ContainsKey(position);

    public bool IsDoor(int id, ShapeType shape) => content.IsDoorwayObject(id) && shape == ShapeType.Wall;

    public bool Connects((ConstructionRoomDefinition Recipe, int Rotation) room,
        (ConstructionRoomDefinition Recipe, int Rotation) neighbor, int side) =>
        HasDoor(room.Recipe, room.Rotation, side) &&
        HasDoor(neighbor.Recipe, neighbor.Rotation, HouseRoomGeometry.OppositeSide(side));

    public bool IsConnected(PlayerOwnedHousePlan plan)
    {
        if (plan.Entrance is not { } entrance)
            return false;

        var placements = plan.Rooms.ToDictionary(room => room.Position);
        if (!placements.ContainsKey(entrance))
            return false;

        return ReachableCount(BuildConnections(placements), entrance, null) == placements.Count;
    }

    public IReadOnlySet<HouseRoomPosition> FindRemovableRooms(PlayerOwnedHousePlan plan, HouseRoomPosition occupied)
    {
        if (plan.Entrance is not { } entrance)
            return new HashSet<HouseRoomPosition>();

        var placements = plan.Rooms.ToDictionary(room => room.Position);
        if (!placements.ContainsKey(entrance))
            return new HashSet<HouseRoomPosition>();

        var connections = BuildConnections(placements);
        return placements.Keys.Where(position => CanRemoveRoom(connections, placements.Count, entrance, position, occupied)).ToHashSet();
    }

    public bool CanRemoveRoom(PlayerOwnedHousePlan plan, HouseRoomPosition candidate, HouseRoomPosition occupied)
    {
        if (plan.Entrance is not { } entrance)
            return false;

        var placements = plan.Rooms.ToDictionary(room => room.Position);
        if (!placements.ContainsKey(entrance) || !placements.ContainsKey(candidate))
            return false;

        return CanRemoveRoom(BuildConnections(placements), placements.Count, entrance, candidate, occupied);
    }

    private static bool CanRemoveRoom(IReadOnlyDictionary<HouseRoomPosition, List<HouseRoomPosition>> connections,
        int roomCount, HouseRoomPosition entrance, HouseRoomPosition candidate, HouseRoomPosition occupied) =>
        candidate != entrance && candidate != occupied && ReachableCount(connections, entrance, candidate) == roomCount - 1;

    private Dictionary<HouseRoomPosition, List<HouseRoomPosition>> BuildConnections(
        IReadOnlyDictionary<HouseRoomPosition, HouseRoomPlacement> placements)
    {
        var connections = placements.Keys.ToDictionary(position => position, _ => new List<HouseRoomPosition>());
        foreach (var room in placements.Values)
        {
            for (var side = 1; side <= 2; side++)
            {
                var neighborPosition = HouseRoomGeometry.Adjacent(room.Position, side);
                if (!placements.TryGetValue(neighborPosition, out var neighbor) ||
                    !Connects((rooms[room.Position], room.Rotation), (rooms[neighborPosition], neighbor.Rotation), side))
                    continue;

                connections[room.Position].Add(neighborPosition);
                connections[neighborPosition].Add(room.Position);
            }
        }

        return connections;
    }

    private static int ReachableCount(IReadOnlyDictionary<HouseRoomPosition, List<HouseRoomPosition>> connections, HouseRoomPosition entrance,
        HouseRoomPosition? excluded)
    {
        var reachable = new HashSet<HouseRoomPosition> { entrance };
        var pending = new Queue<HouseRoomPosition>();
        pending.Enqueue(entrance);
        while (pending.TryDequeue(out var position))
        {
            foreach (var neighbor in connections[position].Where(neighbor => neighbor != excluded && !reachable.Contains(neighbor)))
            {
                reachable.Add(neighbor);
                pending.Enqueue(neighbor);
            }
        }

        return reachable.Count;
    }

    public ConstructionRoomDefinition RoomDefinition(HouseRoomPosition position) => rooms[position];

    public void Add(HouseRoomPosition position, ConstructionRoomDefinition definition) => rooms.Add(position, definition);

    public void Remove(HouseRoomPosition position) => rooms.Remove(position);

    private bool HasDoor(ConstructionRoomDefinition recipe, int rotation, int side)
    {
        var regionId = ((recipe.SourceX >> 3) << 8) | (recipe.SourceY >> 3);
        if (!templates.TryGetValue(regionId, out var template))
            return false;

        var sourceSide = (side - rotation) & 3;
        var sourcePosition = new HouseRoomPosition(recipe.SourceX & 7, recipe.SourceY & 7, 0);
        var objects = template.GetSourceObjects(0, sourcePosition.X, sourcePosition.Y);
        for (var half = 0; half < 2; half++)
        {
            var (x, y) = HouseRoomGeometry.DoorPosition(sourcePosition, sourceSide, half);
            if (!objects.Any(obj => obj.LocalX == x && obj.LocalY == y && obj.Rotation == sourceSide && IsDoor(obj.Id, obj.Shape)))
                return false;
        }

        return true;
    }
}
