using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

public interface IConstructionSkillService
{
    int HousePrice { get; }
    ConstructionPortalAction? FindPortalAction(IGameObject target, bool hasHouse);
    IReadOnlyList<ConstructionRoomDefinition> FindAvailableRooms(ICharacter character, int x, int y, int roomCount);
    IReadOnlyList<ConstructionFurnitureDefinition> FindFurnitureChoices(ICharacter character, ConstructionHotspotDefinition hotspot,
        ConstructionFurnitureDefinition? installed, ConstructionFurnitureAction action);

    bool TryBuyHouse(ICharacter character);
    bool TryBuildRoom(ICharacter character, ConstructionRoomDefinition room);
    bool TrySpendFurnitureMaterials(ICharacter character, ConstructionFurnitureDefinition recipe);
    void AwardFurnitureExperience(ICharacter character, ConstructionFurnitureDefinition recipe);
    bool TryMakeFlatpack(ICharacter character, ConstructionFurnitureDefinition recipe);
    bool TryInstallFlatpack(ICharacter character, ConstructionFurnitureDefinition recipe);
}
