using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseChapelMusicalObject(HouseConstructionInteraction construction) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner) is not { } furnishing ||
            furnishing.HotspotGroup.Value != "ChapelMusical")
            return false;

        clicker.SendChatMessage(furnishing.Content.InteractionMessage ?? "You play the instrument.");
        return true;
    }
}
