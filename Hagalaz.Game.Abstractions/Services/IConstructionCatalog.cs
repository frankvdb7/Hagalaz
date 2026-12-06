using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

public interface IConstructionCatalog
{
    ImmutableArray<ConstructionRoomDefinition> Rooms { get; }
    ImmutableArray<ConstructionHotspotDefinition> Hotspots { get; }
    ImmutableArray<ConstructionFurnitureDefinition> Furniture { get; }
    ConstructionProgression Progression { get; }
    ConstructionKitchenContent KitchenContent { get; }
    ImmutableArray<int> HouseKitchenItemScriptIds { get; }
}
