using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Magic.TeleportSpells;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HousePortalChamberObject(HouseConstructionInteraction construction, IHouseFeatureService features,
    ITeleportSpellCatalog teleports) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner) is not { HotspotGroup: var group })
            return false;

        if (group == ConstructionFurnitureGroup.PortalFrame && features.FindPortalArrival(clicker, Owner) is { } spell)
        {
            new StandardTeleportScript(spell.SpellBook, spell.CoordX, spell.CoordY, spell.CoordZ, spell.Distance).PerformTeleport(clicker);
            return true;
        }

        if (group != ConstructionFurnitureGroup.PortalFocus)
            return false;

        var frames = features.FindPortalFrames(clicker, Owner);
        if (frames.Count == 0)
        {
            clicker.SendChatMessage("You need a portal frame in this room before you can direct it.");
            return true;
        }

        HouseConstructionMenu.OfferChoices(clicker, Owner, frames.Select(frame =>
            (FrameLabel(frame.HotspotKey), (Action)(() => OfferDestinations(clicker, frame.Frame)))));
        return true;
    }

    private void OfferDestinations(ICharacter clicker, IGameObject frame)
    {
        var destinations = Construction.Catalog.HouseContent.Features!.PortalDestinations
            .Where(destination => destination.FindSpell(teleports) is not null);
        HouseConstructionMenu.OfferChoices(clicker, Owner, destinations.Select(destination =>
            (destination.Key, (Action)(() => features.QueuePortalDirection(clicker, Owner, frame, destination.Key)))));
    }

    private static string FrameLabel(string hotspotKey) => hotspotKey switch
    {
        "PortalWest" => "Portal 1",
        "PortalNorth" => "Portal 2",
        "PortalEast" => "Portal 3",
        _ => hotspotKey
    };
}
