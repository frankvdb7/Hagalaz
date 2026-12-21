using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseMenagerieObeliskObject(HouseConstructionInteraction construction) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner)?.HotspotGroup.Value != "MenagerieObelisk")
            return false;

        clicker.SendChatMessage(clicker.Statistics.HealSkill(StatisticsConstants.Summoning, 99) != 0
            ? "A magical force restored your summoning."
            : "You cannot restore any more summoning points.");
        return true;
    }
}
