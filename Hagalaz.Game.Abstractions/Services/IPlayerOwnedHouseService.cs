using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

public enum PlayerOwnedHouseAction
{
    BuyHouse,
    Enter,
    EnterBuildingMode,
    BuildRoom,
    RemoveRoom,
    BuildFurniture,
    UpgradeFurniture,
    MakeFlatpack,
    InstallFlatpack,
    RemoveFurniture,
    Leave
}

public sealed record HouseRoomOption(string RoomKey, int X, int Y, int Rotation, int Generation);

public interface IPlayerOwnedHouseService
{
    bool IsInHouse(ICharacter character);
    ConstructionFurnitureDefinition? FindInstalledFurniture(ICharacter character, IGameObject target);
    bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action);
    IReadOnlyList<HouseRoomOption> FindRoomOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action);
    IReadOnlyList<ConstructionFurnitureKey> FindFurnitureChoices(ICharacter character, IGameObject target, PlayerOwnedHouseAction action);
    void QueueRoomAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseRoomOption option);
    void QueueAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action);
    void QueueFurnitureChoice(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey);
    void QueueInstallFlatpack(ICharacter character, IGameObject target, int flatpackItemId);
}
