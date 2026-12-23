using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseStudyTelescopeObject(HouseConstructionInteraction construction, IHouseFeatureService features)
    : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click || features.IsTelescopeBlocked(clicker, Owner) is not { } blocked)
            return false;

        clicker.SendChatMessage(blocked
            ? "What's this? A close up of a wall!"
            : "You look through the telescope, but you can't see any shooting stars.");
        return true;
    }
}
