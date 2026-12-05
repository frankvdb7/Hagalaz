using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

public interface IConstructionSkillService
{
    int HousePrice { get; }
    bool CanAddRoom(ICharacter character, int x, int y, int roomCount);

    bool TryBuyHouse(ICharacter character);
    bool TryBuildRoom(ICharacter character, ConstructionRoomDefinition room);
    bool TrySpendFurnitureMaterials(ICharacter character, ConstructionFurnitureDefinition recipe);
    void AwardFurnitureExperience(ICharacter character, ConstructionFurnitureDefinition recipe);
    bool TryMakeFlatpack(ICharacter character, ConstructionFurnitureDefinition recipe);
    bool TryInstallFlatpack(ICharacter character, ConstructionFurnitureDefinition recipe);
}
