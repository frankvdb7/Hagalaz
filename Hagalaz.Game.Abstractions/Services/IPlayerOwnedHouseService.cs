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
    Leave,
    ClimbStairs
}

public enum HouseStairDirection
{
    Automatic,
    Up,
    Down
}

public sealed record HouseRoomOption(string RoomKey, int X, int Y, int Rotation, int Generation, int Floor = 0);

public sealed record HousePortalFrameOption(string HotspotKey, IGameObject Frame);

public interface IPlayerOwnedHouseService
{
    bool IsInHouse(ICharacter character);
    ConstructionFurnitureDefinition? FindInstalledFurniture(ICharacter character, IGameObject target);
    bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseStairDirection direction = HouseStairDirection.Automatic);
    IReadOnlyList<HouseRoomOption> FindRoomOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseStairDirection direction = HouseStairDirection.Automatic);
    IReadOnlyList<ConstructionFurnitureDefinition> FindFurnitureChoices(ICharacter character, IGameObject target, PlayerOwnedHouseAction action);
    void QueueRoomAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseRoomOption option);
    void QueueAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseStairDirection direction = HouseStairDirection.Automatic);
    void QueueFurnitureChoice(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey, bool descends = false);
}

public interface IHouseFeatureService
{
    IReadOnlyList<HousePortalFrameOption> FindPortalFrames(ICharacter character, IGameObject focus);
    TeleportSpellDto? FindPortalArrival(ICharacter character, IGameObject frame);
    void QueuePortalDirection(ICharacter character, IGameObject focus, IGameObject frame, string destinationKey);
    IReadOnlyList<int> FindStoredCostumeItems(ICharacter character, IGameObject target);
    void QueueStoreCostumeItem(ICharacter character, IGameObject target, int itemId);
    void QueueWithdrawCostumeItem(ICharacter character, IGameObject target, int itemId);
    double FindChapelOfferingMultiplier(ICharacter character, IGameObject altar);
    bool? IsTelescopeBlocked(ICharacter character, IGameObject telescope);
}
