using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;

namespace Hagalaz.Game.Abstractions.Services;

public enum PlayerOwnedHouseAction
{
    BuyHouse,
    Enter,
    EnterBuildingMode,
    BuildRoom,
    RemoveRoom,
    BuildChair,
    RemoveChair,
    Leave
}

public sealed record HouseRoomOption(string RoomKey, int X, int Y, int Rotation, int Generation);

public interface IPlayerOwnedHouseService
{
    PlayerOwnedHouseAction? FindAction(ICharacter character, IGameObject target, GameObjectClickType click);
    IReadOnlyList<HouseRoomOption> FindRoomOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action);
    void ConfirmRoom(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseRoomOption option);
    void Confirm(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int? previewItemId = null);
}
