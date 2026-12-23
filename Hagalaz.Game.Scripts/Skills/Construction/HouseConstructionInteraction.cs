using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Microsoft.Extensions.DependencyInjection;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseConstructionInteraction(IPlayerOwnedHouseService houses, HouseConstructionMenu menu,
    IConstructionCatalog catalog)
{
    internal IConstructionCatalog Catalog => catalog;
    public bool TryHandleClick(ICharacter clicker, IGameObject target, GameObjectClickType clickType)
    {
        var installed = clickType is GameObjectClickType.Option1Click or GameObjectClickType.Option2Click or GameObjectClickType.Option3Click
            ? FindInstalledFurniture(clicker, target) : null;
        if (installed is { Content.OpenTrapdoorObjectId: > 0 } trapdoor && ToggleTrapdoor(clicker, target, clickType, trapdoor))
            return true;
        if (installed?.IsSpiralStaircase == true)
        {
            var direction = clickType switch
            {
                GameObjectClickType.Option2Click => HouseStairDirection.Up,
                GameObjectClickType.Option3Click => HouseStairDirection.Down,
                _ => HouseStairDirection.Automatic
            };
            OfferSpiralTravel(clicker, target, direction);
            return true;
        }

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

        if (clickType != GameObjectClickType.Option1Click ||
            installed?.Content is not ({ DownstairsObjectId: > 0 } or { IsDungeonEntrance: true } or { OublietteLadderObjectId: > 0 }))
            return false;

        clicker.SendChatMessage("You can't reach another floor from this staircase.");
        return true;
    }

    private static bool ToggleTrapdoor(ICharacter clicker, IGameObject target, GameObjectClickType click,
        ConstructionFurnitureDefinition recipe)
    {
        var next = click switch
        {
            GameObjectClickType.Option1Click when target.Id == recipe.ObjectId => recipe.Content.OpenTrapdoorObjectId,
            GameObjectClickType.Option2Click when target.Id == recipe.Content.OpenTrapdoorObjectId => recipe.ObjectId,
            _ => 0
        };
        if (next == 0)
            return false;

        clicker.ServiceProvider.GetRequiredService<IGameObjectService>()
            .UpdateGameObject(new GameObjectUpdate { Instance = target, Id = next, Rotation = target.Rotation });
        return true;
    }

    private void OfferSpiralTravel(ICharacter clicker, IGameObject target, HouseStairDirection direction)
    {
        var up = direction == HouseStairDirection.Down ? null : SpiralOption(clicker, target, HouseStairDirection.Up);
        var down = direction == HouseStairDirection.Up ? null : SpiralOption(clicker, target, HouseStairDirection.Down);

        if (up is { } upper && down is { } lower)
            HouseConstructionMenu.OfferChoices(clicker, target, [upper, lower]);
        else if ((up ?? down) is { } option)
            option.Run();
        else
            clicker.SendChatMessage("You can't reach another floor in that direction.");
    }

    private (string Text, Action Run)? SpiralOption(ICharacter clicker, IGameObject target, HouseStairDirection direction)
    {
        var up = direction == HouseStairDirection.Up;
        if (houses.CanPerformAction(clicker, target, ClimbStairs, direction))
            return (up ? "Climb up" : "Climb down", () => houses.QueueAction(clicker, target, ClimbStairs, direction));

        var rooms = houses.FindRoomOptions(clicker, target, BuildRoom, direction);
        return rooms.Count == 0 ? null :
            (up ? "Build room above" : "Build room below", () => menu.OfferRooms(clicker, target, BuildRoom, rooms));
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
            case RemoveRoom:
                menu.OfferRooms(clicker, target, RemoveRoom, houses.FindRoomOptions(clicker, target, RemoveRoom));
                return true;
            case RemoveFurniture:
                menu.Offer(clicker, target, ("Remove this furniture", RemoveFurniture));
                return true;
            case Leave:
                menu.OfferLeave(clicker, target);
                return true;
            case ClimbStairs:
                houses.QueueAction(clicker, target, ClimbStairs);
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
            GameObjectClickType.Option1Click => [BuyHouse, Enter, Leave, ClimbStairs, BuildRoom, MakeFlatpack],
            GameObjectClickType.Option4Click => [UpgradeFurniture, RemoveRoom],
            GameObjectClickType.Option5Click => [BuildRoom, RemoveFurniture, BuildFurniture],
            _ => []
        };
    }
}
