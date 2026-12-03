using System.Linq;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Services.GameWorld.Services;

internal static class HouseRoomGeometry
{
    internal static bool IsDoor(int id, ShapeType shape) => id is 15313 or 15314 && shape == ShapeType.Wall;

    internal static HouseRoomTile Adjacent(HouseRoomTile tile, int side) => side switch
    {
        0 => tile with { X = tile.X - 1 },
        1 => tile with { Y = tile.Y + 1 },
        2 => tile with { X = tile.X + 1 },
        3 => tile with { Y = tile.Y - 1 },
        _ => throw new ArgumentOutOfRangeException(nameof(side))
    };

    internal static (int X, int Y) DoorPosition(HouseRoomTile tile, int side, int half) => side switch
    {
        0 => (tile.X * 8, tile.Y * 8 + 3 + half),
        1 => (tile.X * 8 + 3 + half, tile.Y * 8 + 7),
        2 => (tile.X * 8 + 7, tile.Y * 8 + 3 + half),
        3 => (tile.X * 8 + 3 + half, tile.Y * 8),
        _ => throw new ArgumentOutOfRangeException(nameof(side))
    };

    internal static MapRegionPartMapping Mapping(HouseRoomPlacement room, ConstructionRoomDefinition recipe) =>
        new(room.Tile.X, room.Tile.Y, 0, recipe.SourceX, recipe.SourceY, 0, room.Rotation);

    internal static bool HasDoor(ConstructionRoomDefinition recipe, int rotation, int side,
        IReadOnlyDictionary<int, MapRegionTemplate> templates)
    {
        var regionId = ((recipe.SourceX >> 3) << 8) | (recipe.SourceY >> 3);
        if (!templates.TryGetValue(regionId, out var template))
            return false;

        var sourceSide = (side - rotation) & 3;
        var sourceTile = new HouseRoomTile(recipe.SourceX & 7, recipe.SourceY & 7, 0);
        var objects = template.GetSourceObjects(0, sourceTile.X, sourceTile.Y);
        for (var half = 0; half < 2; half++)
        {
            var (x, y) = DoorPosition(sourceTile, sourceSide, half);
            if (!objects.Any(obj => obj.LocalX == x && obj.LocalY == y && obj.Rotation == sourceSide && IsDoor(obj.Id, obj.Shape)))
                return false;
        }

        return true;
    }

    internal static bool IsConnected(PlayerOwnedHousePlan plan, IReadOnlyList<ConstructionRoomDefinition> recipes,
        IReadOnlyDictionary<int, MapRegionTemplate> templates)
    {
        if (plan.Entrance is not { } entrance)
            return false;

        var byTile = plan.Rooms.ToDictionary(room => room.Tile);
        if (!byTile.ContainsKey(entrance))
            return false;

        var byKey = recipes.ToDictionary(recipe => recipe.Key, StringComparer.Ordinal);
        var reachable = new HashSet<HouseRoomTile> { entrance };
        var pending = new Queue<HouseRoomTile>();
        pending.Enqueue(entrance);
        while (pending.TryDequeue(out var tile))
        {
            var room = byTile[tile];
            for (var side = 0; side < 4; side++)
            {
                var next = Adjacent(tile, side);
                if (!reachable.Contains(next) && byTile.TryGetValue(next, out var neighbor) &&
                    HasDoor(byKey[room.RoomKey], room.Rotation, side, templates) &&
                    HasDoor(byKey[neighbor.RoomKey], neighbor.Rotation, (side + 2) & 3, templates))
                {
                    reachable.Add(next);
                    pending.Enqueue(next);
                }
            }
        }

        return reachable.Count == byTile.Count;
    }
}
