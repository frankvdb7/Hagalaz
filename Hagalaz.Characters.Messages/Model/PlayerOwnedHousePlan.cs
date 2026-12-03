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
    private static readonly HouseRoomPlacement Parlour = new(new(4, 3, 0), "Parlour", 0, []);
    private static readonly HouseFurnishing Chair = new("ChairEast", "CrudeWoodenChair");

    public static PlayerOwnedHousePlan FromCompactLayout(PlayerOwnedHouseLayout layout) => layout switch
    {
        PlayerOwnedHouseLayout.Unowned => new(CurrentVersion, null, []),
        PlayerOwnedHouseLayout.Garden => new(CurrentVersion, Garden.Tile, [Garden]),
        PlayerOwnedHouseLayout.EmptyParlour => new(CurrentVersion, Garden.Tile, [Garden, Parlour]),
        PlayerOwnedHouseLayout.FurnishedParlour => new(CurrentVersion, Garden.Tile, [Garden, Parlour with { Furnishings = [Chair] }]),
        _ => throw new ArgumentOutOfRangeException(nameof(layout), layout, "Unknown compact house layout.")
    };

    public PlayerOwnedHouseLayout? GetCompactLayout()
    {
        if (Version != CurrentVersion || Rooms.IsDefault)
            return null;
        if (Entrance is null && Rooms.IsEmpty)
            return PlayerOwnedHouseLayout.Unowned;
        if (Entrance != Garden.Tile || Rooms.Length is < 1 or > 2 ||
            !Rooms.Any(room => room is not null && Matches(room, Garden) && !room.Furnishings.IsDefault && room.Furnishings.IsEmpty))
            return null;
        if (Rooms.Length == 1)
            return PlayerOwnedHouseLayout.Garden;

        var parlour = Rooms.FirstOrDefault(room => room is not null && Matches(room, Parlour));
        if (parlour is null || parlour.Furnishings.IsDefault)
            return null;

        return parlour.Furnishings switch
        {
            { IsEmpty: true } => PlayerOwnedHouseLayout.EmptyParlour,
            [var furniture] when furniture == Chair => PlayerOwnedHouseLayout.FurnishedParlour,
            _ => null
        };
    }

    private static bool Matches(HouseRoomPlacement placed, HouseRoomPlacement original) =>
        placed.Tile == original.Tile && placed.RoomKey == original.RoomKey && placed.Rotation == original.Rotation;
}
