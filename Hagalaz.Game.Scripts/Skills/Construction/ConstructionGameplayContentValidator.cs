using System;
using System.Collections.Immutable;
using System.Linq;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class ConstructionGameplayContentValidator : IConstructionGameplayContentValidator
{
    public void Validate(ConstructionHouseContent house, ConstructionKitchenContent kitchen,
        ImmutableArray<ConstructionRoomDefinition> rooms, ImmutableArray<ConstructionHotspotDefinition> hotspots,
        ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        if (!rooms.Any(room => room.Key == house.StarterRoomKey) || house.StarterRoomPosition.Floor != 0)
            throw new InvalidOperationException("The configured Construction starter room is unavailable.");

        HouseKitchenItemScriptFactory.Validate(kitchen);
        HouseFurnitureScriptFactory.Validate(kitchen, hotspots, furniture);
        ConstructionSkillService.ValidateCatalog(furniture);
    }
}
