using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Magic.TeleportSpells;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseMountedGloryObject(HouseConstructionInteraction construction) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner) is not { Content.TeleportDestinations: { IsDefaultOrEmpty: false } destinations })
            return false;

        HouseConstructionMenu.OfferChoices(clicker, Owner,
            destinations.Select(destination => (destination.Name, (Action)(() => Teleport(clicker, destination)))));
        return true;
    }

    private static void Teleport(ICharacter clicker, ConstructionTeleportDestination destination) =>
        new StandardTeleportScript(MagicBook.StandardBook, destination.X, destination.Y, destination.Z, destination.Distance)
            .PerformTeleport(clicker);
}
