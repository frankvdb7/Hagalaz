using Hagalaz.Characters.Messages.Model;

namespace Hagalaz.Services.GameWorld.Model.Creatures.Characters;

internal interface IPlayerOwnedHouseOwner
{
    PlayerOwnedHousePlan? HousePlan { get; set; }
}
