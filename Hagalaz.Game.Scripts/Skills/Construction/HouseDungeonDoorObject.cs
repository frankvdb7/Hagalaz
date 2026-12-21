using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseDungeonDoorObject(HouseConstructionInteraction construction) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (Construction.FindInstalledFurniture(clicker, Owner) is not { } furnishing ||
            furnishing.HotspotGroup.Value is not ("DungeonDoor" or "OubliettePrison"))
            return false;

        switch (clickType)
        {
            case GameObjectClickType.Option1Click:
                clicker.SendChatMessage("The dungeon door is unlocked while challenge mode is off.");
                return true;
            case GameObjectClickType.Option2Click:
                clicker.SendChatMessage("You inspect the lock; the dungeon door is not locked.");
                return true;
            case GameObjectClickType.Option3Click:
                clicker.SendChatMessage("There is no need to force an unlocked dungeon door.");
                return true;
            default:
                return false;
        }
    }
}
