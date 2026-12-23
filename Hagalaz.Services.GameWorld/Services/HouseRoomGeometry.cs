using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Services.GameWorld.Services;

internal static class HouseRoomGeometry
{
    internal static int OppositeSide(int side) => (side + 2) & 3;

    internal const int Basement = -1;
    internal const string DungeonStairs = "DungeonStairs";
    internal const string Oubliette = "Oubliette";
    internal static readonly ConstructionFurnitureKey GardenReturnStaircase = new("OakStaircase");

    internal static bool CanBuildDescending(ConstructionFurnitureDefinition recipe, int floor) =>
        floor == 0 && recipe.Content.DownstairsObjectId > 0 && !recipe.IsSpiralStaircase;

    internal static bool CanReachFromGround(ConstructionFurnitureDefinition recipe, bool descends, int floor) => floor switch
    {
        1 => recipe.Content.DownstairsObjectId > 0 && !descends,
        Basement => recipe.Content.IsDungeonEntrance || recipe.Content.OublietteLadderObjectId > 0 || recipe.IsSpiralStaircase || descends,
        _ => false
    };

    internal static bool StaircasesMatch(ConstructionFurnitureDefinition ground, bool descends,
        ConstructionFurnitureDefinition adjacent, int floor) =>
        CanReachFromGround(ground, descends, floor) &&
        adjacent.Key == (ground.Content.IsDungeonEntrance ? GardenReturnStaircase : ground.Key);

    internal static bool SupportsFloor(ConstructionRoomKey key, int floor) => floor switch
    {
        Basement => IsDungeonRoom(key),
        0 => !IsDungeonRoom(key),
        1 => !IsDungeonRoom(key) && key.Value is not ("Garden" or "FormalGarden" or "Menagerie" or "ThroneRoom"),
        _ => false
    };

    private static bool IsDungeonRoom(ConstructionRoomKey key) =>
        key.Value is DungeonStairs or "DungeonCorridor" or "DungeonJunction" or Oubliette or "TreasureRoom";

    internal static int MapPlane(int floor) => Math.Max(floor, 0);

    internal static ConstructionRoomDefinition TemplateFor(ConstructionRoomDefinition recipe, int floor) =>
        floor == 1 && recipe.Key.Value is "SkillHall" or "QuestHall" ? recipe with { SourceX = recipe.SourceX + 2 } : recipe;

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
        new(room.Position.X, room.Position.Y, MapPlane(room.Position.Floor), recipe.SourceX, recipe.SourceY, MapPlane(room.Position.Floor), room.Rotation);
}
