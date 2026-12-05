using System.Collections.Immutable;

namespace Hagalaz.Game.Abstractions.Services.Model;

public sealed record ConstructionRoomDefinition(string Key, string Name, int RequiredLevel, int CoinCost, int SourceX, int SourceY);

public sealed record ConstructionIngredient(int ItemId, int Count);

public sealed record ConstructionFurnitureDefinition(string Key, int ObjectId, int PreviewItemId, int RequiredLevel,
    ImmutableArray<ConstructionIngredient> Ingredients, ImmutableArray<int> NailItemIds, int NailCount, int HammerItemId, int SawItemId,
    double BaseExperience, string HotspotGroup = "Chair", string? PredecessorKey = null,
    int FlatpackItemId = 0, int FlatpackLevelLimit = 0, int RequiredCookingLevel = 0, int CompanionObjectId = 0)
{
    // Revision 742 stores each rug's corner, edge, and centre as consecutive objects.
    public int RugCornerObjectId => HotspotGroup == "Rug" ? ObjectId - 2 : 0;
}
