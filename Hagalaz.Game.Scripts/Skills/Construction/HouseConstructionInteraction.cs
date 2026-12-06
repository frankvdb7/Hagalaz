using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseConstructionInteraction(IPlayerOwnedHouseService houses, IConstructionCatalog catalog, HouseConstructionMenu menu)
{
    public bool TryHandleClick(ICharacter clicker, IGameObject target, GameObjectClickType clickType)
    {
        var action = FindAction(clicker, target, clickType);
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
            case BuildFurniture:
            case UpgradeFurniture:
            case MakeFlatpack:
                menu.OfferFurniture(clicker, target, action.Value);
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

    public ConstructionFurnitureDefinition? FindInstalledKitchenFurniture(ICharacter character, IGameObject target) =>
        FindInstalledFurniture(character, target) is { HotspotGroup.Value: var group } recipe && group.StartsWith("Kitchen", StringComparison.Ordinal)
            ? recipe : null;

    public bool TryInstallFlatpack(IItem used, ICharacter character, IGameObject target)
    {
        var recipe = catalog.Furniture.FirstOrDefault(recipe => recipe.FlatpackItemId != 0 && recipe.FlatpackItemId == used.Id);
        if (recipe is null || !houses.FindFurnitureProducts(character, target, BuildFurniture).Contains(recipe.PreviewItemId))
            return false;

        houses.QueueInstallFlatpack(character, target, used.Id);
        return true;
    }

    private PlayerOwnedHouseAction? FindAction(ICharacter character, IGameObject target, GameObjectClickType click)
    {
        ReadOnlySpan<PlayerOwnedHouseAction> candidates = click switch
        {
            GameObjectClickType.Option1Click => [BuyHouse, Enter, Leave, MakeFlatpack],
            GameObjectClickType.Option4Click => [UpgradeFurniture],
            GameObjectClickType.Option5Click => [BuildRoom, RemoveFurniture, BuildFurniture],
            _ => []
        };
        foreach (var action in candidates)
            if (houses.CanPerformAction(character, target, action))
                return action;

        return null;
    }
}
