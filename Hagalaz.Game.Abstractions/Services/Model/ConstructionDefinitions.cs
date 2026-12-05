using System.Collections.Immutable;
using System.Collections.Generic;

namespace Hagalaz.Game.Abstractions.Services.Model;

public sealed record ConstructionRoomDefinition(string Key, string Name, int RequiredLevel, int CoinCost, int SourceX, int SourceY);

public sealed record ConstructionHotspotDefinition(string RoomKey, string Key, string FurnitureGroup, int PrimaryMarkerId,
    int? CompanionMarkerId = null, int? CornerMarkerId = null)
{
    public bool MatchesMarker(int id) => id == PrimaryMarkerId || id == CompanionMarkerId || id == CornerMarkerId;

    public IEnumerable<int> MarkerIds()
    {
        yield return PrimaryMarkerId;
        if (CompanionMarkerId is { } companion)
            yield return companion;
        if (CornerMarkerId is { } corner)
            yield return corner;
    }
}

public sealed record ConstructionIngredient(int ItemId, int Count);

public sealed record ConstructionFurnitureDefinition(string Key, int ObjectId, int PreviewItemId, int RequiredLevel,
    ImmutableArray<ConstructionIngredient> Ingredients, ImmutableArray<int> NailItemIds, int NailCount, int HammerItemId, int SawItemId,
    double BaseExperience, string HotspotGroup = "Chair", string? PredecessorKey = null,
    int FlatpackItemId = 0, int FlatpackLevelLimit = 0, int RequiredCookingLevel = 0, int CompanionObjectId = 0)
{
    // Revision 742 stores each rug's corner, edge, and centre as consecutive objects.
    public int RugCornerObjectId => HotspotGroup == "Rug" ? ObjectId - 2 : 0;

    public IEnumerable<int> PlacedObjectIds()
    {
        yield return ObjectId;
        if (CompanionObjectId > 0)
            yield return CompanionObjectId;
        if (RugCornerObjectId > 0)
            yield return RugCornerObjectId;
    }
}
