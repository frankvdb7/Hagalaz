using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

public interface IConstructionCatalog
{
    ImmutableArray<ConstructionRoomDefinition> Rooms { get; }
    ImmutableArray<ConstructionHotspotDefinition> Hotspots { get; }
    ImmutableArray<ConstructionFurnitureDefinition> Furniture { get; }
    ConstructionProgression Progression { get; }
    ConstructionHouseContent HouseContent { get; }
    ConstructionKitchenContent KitchenContent { get; }
}

public interface IConstructionGameplayContentValidator
{
    void Validate(ConstructionHouseContent house, ConstructionKitchenContent kitchen,
        ImmutableArray<ConstructionRoomDefinition> rooms, ImmutableArray<ConstructionHotspotDefinition> hotspots,
        ImmutableArray<ConstructionFurnitureDefinition> furniture);
}
