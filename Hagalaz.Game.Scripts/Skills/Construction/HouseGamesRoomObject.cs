using System;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseGamesRoomObject(HouseConstructionInteraction construction) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner) is not { } furnishing)
            return false;

        switch (furnishing.HotspotGroup.Value)
        {
            case "GamesRanging":
            {
                var ranged = Math.Clamp(clicker.Statistics.GetSkillLevel(StatisticsConstants.Ranged), 1, 99);
                var hit = Random.Shared.Next(100) < 35 + 60 * (ranged - 1) / 98;
                var message = hit
                    ? furnishing.Content.InteractionMessage ?? "Your shot hits the target!"
                    : furnishing.Content.FailMessage ?? "Your shot misses the target.";
                clicker.SendChatMessage(message);
                return true;
            }
            case "GamesAttackStone":
                clicker.SendChatMessage("You test your strike against the attack stone.");
                return true;
            case "GamesElementalBalance":
                clicker.SendChatMessage("You channel elemental energy into the magical balance.");
                return true;
            case "GamesRoomGame":
                clicker.SendChatMessage("You activate the parlour game.");
                return true;
            case "GamesPrizeChest":
                clicker.SendChatMessage("The prize chest is currently empty.");
                return true;
            default:
                return false;
        }
    }
}
