using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Services.GameWorld.Services;

internal static class HouseRoomGeometry
{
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
}
