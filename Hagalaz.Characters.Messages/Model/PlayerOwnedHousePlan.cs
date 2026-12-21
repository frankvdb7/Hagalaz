using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Hagalaz.Characters.Messages.Model;

/// <summary>Position of one 8-by-8 map part in the house room grid.</summary>
/// <param name="X">Room column index within the plot.</param>
/// <param name="Y">Room row index within the plot.</param>
/// <param name="Floor">Floor index within the plot.</param>
public readonly record struct HouseRoomPosition(int X, int Y, int Floor)
{
    public bool IsWithinPlot() => X is >= 0 and < 7 && Y is >= 0 and < 7 && Floor is >= -1 and <= 1;
}

public sealed record HousePortalConfiguration(string DestinationKey);

public sealed record HouseFurnishing(string HotspotKey, string? RecipeKey, HousePortalConfiguration? Portal = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Descends = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ImmutableArray<int>? StoredItemIds = null);

public sealed record HouseRoomPlacement(HouseRoomPosition Position, string RoomKey, byte Rotation, ImmutableArray<HouseFurnishing> Furnishings);

public sealed record PlayerOwnedHousePlan(int Version, HouseRoomPosition? Entrance, ImmutableArray<HouseRoomPlacement> Rooms)
{
    public const int CurrentVersion = 1;
    public const int MaximumRoomCount = 32;

    public static PlayerOwnedHousePlan Unowned { get; } = new(CurrentVersion, null, []);
}
