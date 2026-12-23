using System;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseClockObject(HouseConstructionInteraction construction, TimeProvider timeProvider) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner)?.HotspotGroup != ConstructionFurnitureGroup.Clock)
            return false;

        clicker.SendChatMessage(FormattableString.Invariant($"The clock reads {timeProvider.GetUtcNow():HH:mm} UTC."));
        return true;
    }
}
