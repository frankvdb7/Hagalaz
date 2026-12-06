using System.Linq;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Services.GameWorld.Services;

internal static class HouseRoomGeometry
{
    internal static bool IsDoor(int id, ShapeType shape, ConstructionHouseContent content) =>
        content.IsDoorwayObject(id) && shape == ShapeType.Wall;

    internal static int OppositeSide(int side) => (side + 2) & 3;

    internal static HouseRoomPosition PositionOf(ILocation tile) => new(tile.RegionLocalX >> 3, tile.RegionLocalY >> 3, tile.Z);

    internal static HouseRoomPosition Adjacent(HouseRoomPosition position, int side) => side switch
    {
        0 => position with { X = position.X - 1 },
        1 => position with { Y = position.Y + 1 },
        2 => position with { X = position.X + 1 },
        3 => position with { Y = position.Y - 1 },
        _ => throw new ArgumentOutOfRangeException(nameof(side))
    };

    internal static (int X, int Y) DoorPosition(HouseRoomPosition position, int side, int half) => side switch
    {
        0 => (position.X * 8, position.Y * 8 + 3 + half),
        1 => (position.X * 8 + 3 + half, position.Y * 8 + 7),
        2 => (position.X * 8 + 7, position.Y * 8 + 3 + half),
        3 => (position.X * 8 + 3 + half, position.Y * 8),
        _ => throw new ArgumentOutOfRangeException(nameof(side))
    };

    internal static MapRegionPartMapping Mapping(HouseRoomPlacement room, ConstructionRoomDefinition recipe) =>
        new(room.Position.X, room.Position.Y, 0, recipe.SourceX, recipe.SourceY, 0, room.Rotation);

    private static bool HasDoor(ConstructionRoomDefinition recipe, int rotation, int side,
        IReadOnlyDictionary<int, MapRegionTemplate> templates, ConstructionHouseContent content)
    {
        var regionId = ((recipe.SourceX >> 3) << 8) | (recipe.SourceY >> 3);
        if (!templates.TryGetValue(regionId, out var template))
            return false;

        var sourceSide = (side - rotation) & 3;
        var sourcePosition = new HouseRoomPosition(recipe.SourceX & 7, recipe.SourceY & 7, 0);
        var objects = template.GetSourceObjects(0, sourcePosition.X, sourcePosition.Y);
        for (var half = 0; half < 2; half++)
        {
            var (x, y) = DoorPosition(sourcePosition, sourceSide, half);
            if (!objects.Any(obj => obj.LocalX == x && obj.LocalY == y && obj.Rotation == sourceSide && IsDoor(obj.Id, obj.Shape, content)))
                return false;
        }

        return true;
    }

    internal static bool Connects((ConstructionRoomDefinition Recipe, int Rotation) room,
        (ConstructionRoomDefinition Recipe, int Rotation) neighbor, int side, IReadOnlyDictionary<int, MapRegionTemplate> templates,
        ConstructionHouseContent content) =>
        HasDoor(room.Recipe, room.Rotation, side, templates, content) &&
        HasDoor(neighbor.Recipe, neighbor.Rotation, OppositeSide(side), templates, content);

    internal static bool IsConnected(PlayerOwnedHousePlan plan, IReadOnlyList<ConstructionRoomDefinition> recipes,
        IReadOnlyDictionary<int, MapRegionTemplate> templates, ConstructionHouseContent content)
    {
        if (plan.Entrance is not { } entrance)
            return false;

        var byPosition = plan.Rooms.ToDictionary(room => room.Position);
        if (!byPosition.ContainsKey(entrance))
            return false;

        var byKey = recipes.ToDictionary(recipe => recipe.Key);
        var reachable = new HashSet<HouseRoomPosition> { entrance };
        var pending = new Queue<HouseRoomPosition>();
        pending.Enqueue(entrance);
        while (pending.TryDequeue(out var position))
        {
            var room = byPosition[position];
            for (var side = 0; side < 4; side++)
            {
                var next = Adjacent(position, side);
                if (!reachable.Contains(next) && byPosition.TryGetValue(next, out var neighbor) &&
                    Connects((byKey[new ConstructionRoomKey(room.RoomKey)], room.Rotation),
                        (byKey[new ConstructionRoomKey(neighbor.RoomKey)], neighbor.Rotation), side, templates, content))
                {
                    reachable.Add(next);
                    pending.Enqueue(next);
                }
            }
        }

        return reachable.Count == byPosition.Count;
    }
}
