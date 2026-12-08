using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Testing;

public static class ConstructionTestDefinitions
{
    public static ConstructionHouseContent HouseContent { get; } = new(
        new ConstructionWorldPosition(2951, 3222, 0, 0), 15478,
        new ConstructionWorldPosition(2953, 3224, 0, 0), 13405, 15361, [15313, 15314],
        ConstructionRoomKey.Garden, new ConstructionRoomGridPosition(3, 3, 0));

    public static ConstructionRoomDefinition Room(string key, string name, int requiredLevel, int coinCost, int sourceX, int sourceY) =>
        new(new ConstructionRoomKey(key), name, sourceX, sourceY, requiredLevel, coinCost);

    public static ConstructionHotspotDefinition Hotspot(string roomKey, string key, string furnitureGroup, int primaryMarkerId,
        int? companionMarkerId = null, int? cornerMarkerId = null) =>
        new(new ConstructionRoomKey(roomKey), key, new ConstructionFurnitureGroup(furnitureGroup), primaryMarkerId,
            companionMarkerId, cornerMarkerId);

    public static ConstructionFurnitureDefinition Furniture(string Key, int ObjectId, int PreviewItemId, int RequiredLevel,
        ImmutableArray<ConstructionIngredient> Ingredients, ImmutableArray<int> NailItemIds, int NailCount, int HammerItemId, int SawItemId,
        double BaseExperience, string HotspotGroup = "Chair", string? PredecessorKey = null,
        int FlatpackItemId = 0, int FlatpackLevelLimit = 0, int RequiredCookingLevel = 0, int CompanionObjectId = 0,
        ConstructionFurnitureContent? Content = null) =>
        new(new ConstructionFurnitureKey(Key), ObjectId, PreviewItemId, RequiredLevel, Ingredients, NailItemIds, NailCount,
            HammerItemId, SawItemId, BaseExperience, new ConstructionFurnitureGroup(HotspotGroup), Content ?? new ConstructionFurnitureContent([]),
            PredecessorKey is null ? null : new ConstructionFurnitureKey(PredecessorKey), FlatpackItemId, FlatpackLevelLimit,
            RequiredCookingLevel, CompanionObjectId);
}
