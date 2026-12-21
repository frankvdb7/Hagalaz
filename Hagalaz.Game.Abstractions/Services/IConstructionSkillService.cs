using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

public interface IConstructionSkillService
{
    int HousePrice { get; }
    bool IsHousePortal(IGameObject target);
    IReadOnlyList<ConstructionRoomDefinition> FindAvailableRooms(ICharacter character, int x, int y, int roomCount);
    ConstructionRoomDefinition? FindAvailableRoom(ICharacter character, int x, int y, int roomCount, ConstructionRoomKey roomKey);
    IReadOnlyList<ConstructionFurnitureDefinition> FindFurnitureChoices(ICharacter character, ConstructionHotspotDefinition hotspot,
        ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action);
    ConstructionFurnitureDefinition? FindFurnitureChoice(ICharacter character, ConstructionHotspotDefinition hotspot,
        ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action, ConstructionFurnitureKey key);

    bool TryBuyHouse(ICharacter character);
    bool TryPayForPortalDirection(ICharacter character, TeleportSpellDto spell);
    void CompletePortalDirection(ICharacter character, TeleportSpellDto spell);
    bool TryStoreCostumeItem(ICharacter character, ConstructionFurnitureGroup group, int itemId);
    bool TryWithdrawCostumeItem(ICharacter character, int itemId);
    void RemoveHouseSupplies(ICharacter character);
    bool TryBuildRoom(ICharacter character, ConstructionRoomDefinition room, ConstructionFurnitureDefinition? staircase = null);
    bool TryMakeFlatpack(ICharacter character, ConstructionFurnitureDefinition recipe);
    bool TryPayForFurniturePlacement(ICharacter character, ConstructionFurnitureDefinition recipe, PlayerOwnedHouseAction action);
    void CompleteFurniturePlacement(ICharacter character, ConstructionFurnitureDefinition recipe, PlayerOwnedHouseAction action);
}
