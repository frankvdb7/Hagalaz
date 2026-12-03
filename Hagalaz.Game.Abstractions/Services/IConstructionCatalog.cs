using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

public interface IConstructionCatalog
{
    ImmutableArray<ConstructionRoomDefinition> Rooms { get; }
    ImmutableArray<ConstructionFurnitureDefinition> Furniture { get; }
}
