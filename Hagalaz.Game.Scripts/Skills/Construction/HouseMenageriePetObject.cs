using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseMenageriePetObject(HouseConstructionInteraction construction) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner) is not { } furnishing)
            return false;

        switch (furnishing.HotspotGroup.Value)
        {
            case "MenageriePetHouse":
                var capacity = furnishing.Content.StorageCapacity;
                clicker.SendChatMessage($"This pet house can hold up to {capacity} pets, but you do not have a pet following you to store.");
                return true;
            case "MenageriePetFeeder":
                clicker.SendChatMessage("The pet feeder is clean and ready for your house pets.");
                return true;
            default:
                return false;
        }
    }
}
