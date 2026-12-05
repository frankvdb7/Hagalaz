using System.Collections.Immutable;

namespace Hagalaz.Characters.Messages.Model;

public readonly record struct HouseRoomTile(int X, int Y, int Floor)
{
    public bool IsWithinPlot() => X is >= 0 and < 7 && Y is >= 0 and < 7 && Floor is >= -1 and <= 1;
}

public sealed record HousePortalConfiguration(string DestinationKey);

public sealed record HouseFurnishing(string HotspotKey, string RecipeKey, HousePortalConfiguration? Portal = null);

public sealed record HouseRoomPlacement(HouseRoomTile Tile, string RoomKey, byte Rotation, ImmutableArray<HouseFurnishing> Furnishings);

public sealed record PlayerOwnedHousePlan(int Version, HouseRoomTile? Entrance, ImmutableArray<HouseRoomPlacement> Rooms)
{
    public const int CurrentVersion = 1;

    private static readonly HouseRoomPlacement Garden = new(new(3, 3, 0), "Garden", 0, []);
    public static PlayerOwnedHousePlan Unowned { get; } = new(CurrentVersion, null, []);
    public static PlayerOwnedHousePlan Starter { get; } = new(CurrentVersion, Garden.Tile, [Garden]);
}
