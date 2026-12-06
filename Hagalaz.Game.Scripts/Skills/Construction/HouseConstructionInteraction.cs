using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseConstructionInteraction(IPlayerOwnedHouseService houses, HouseConstructionMenu menu)
{
    public bool TryHandleClick(ICharacter clicker, IGameObject target, GameObjectClickType clickType)
    {
        foreach (var action in FindActions(clickType))
        {
            if (action is BuildFurniture or UpgradeFurniture or MakeFlatpack)
            {
                var choices = houses.FindFurnitureChoices(clicker, target, action);
                if (choices.Count == 0)
                    continue;

                menu.OfferFurniture(clicker, target, action, choices);
                return true;
            }

            if (houses.CanPerformAction(clicker, target, action))
                return OfferAction(clicker, target, action);
        }

        return false;
    }

    private bool OfferAction(ICharacter clicker, IGameObject target, PlayerOwnedHouseAction action)
    {
        switch (action)
        {
            case BuyHouse:
                menu.Offer(clicker, target, ($"Buy a house for {menu.HousePrice:N0} coins", BuyHouse));
                return true;
            case Enter:
                menu.Offer(clicker, target, ("Enter your house", Enter), ("Enter in building mode", EnterBuildingMode));
                return true;
            case BuildRoom:
                menu.OfferRooms(clicker, target, BuildRoom, houses.FindRoomOptions(clicker, target, BuildRoom));
                return true;
            case RemoveFurniture:
                menu.Offer(clicker, target, ("Remove this furniture", RemoveFurniture));
                return true;
            case Leave:
                var roomOptions = houses.FindRoomOptions(clicker, target, RemoveRoom);
                if (roomOptions.Count == 0)
                    houses.QueueAction(clicker, target, Leave);
                else
                    HouseConstructionMenu.OfferChoices(clicker, target, [("Leave your house", () => houses.QueueAction(clicker, target, Leave)),
                        ("Remove a room", () => menu.OfferRooms(clicker, target, RemoveRoom, roomOptions))]);
                return true;
            default:
                return false;
        }
    }

    public ConstructionFurnitureDefinition? FindInstalledFurniture(ICharacter character, IGameObject target) =>
        houses.FindInstalledFurniture(character, target);

    public void OfferSupplies(ICharacter clicker, IGameObject target, ConstructionFurnitureDefinition furnishing) =>
        menu.OfferSupplies(clicker, target, furnishing);

    public ConstructionFurnitureDefinition? FindInstalledFireplace(ICharacter character, IGameObject target) =>
        FindInstalledFurniture(character, target) is { HotspotGroup: var group } recipe && group == ConstructionFurnitureGroup.Fireplace
            ? recipe : null;

    public bool TryInstallFlatpack(IItem used, ICharacter character, IGameObject target)
    {
        var recipe = houses.FindFurnitureChoices(character, target, InstallFlatpack)
            .FirstOrDefault(candidate => candidate.FlatpackItemId == used.Id);
        if (recipe is null)
            return false;

        houses.QueueFurnitureChoice(character, target, InstallFlatpack, recipe.Key);
        return true;
    }

    private static ReadOnlySpan<PlayerOwnedHouseAction> FindActions(GameObjectClickType click)
    {
        return click switch
        {
            GameObjectClickType.Option1Click => [BuyHouse, Enter, Leave, MakeFlatpack],
            GameObjectClickType.Option4Click => [UpgradeFurniture],
            GameObjectClickType.Option5Click => [BuildRoom, RemoveFurniture, BuildFurniture],
            _ => []
        };
    }
}
