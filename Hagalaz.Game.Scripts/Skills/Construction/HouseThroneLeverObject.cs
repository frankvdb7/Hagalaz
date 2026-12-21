using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseThroneLeverObject(HouseConstructionInteraction construction) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner) is not { } furnishing ||
            furnishing.HotspotGroup.Value != "ThroneLever")
            return false;

        clicker.SendChatMessage("You pull the lever, but the central floor trap is not armed.");
        return true;
    }
}
