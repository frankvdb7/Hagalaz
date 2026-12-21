using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Dialogues.Generic;
using Hagalaz.Game.Scripts.Model.Widgets;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseConstructionMenu(IPlayerOwnedHouseService houses, IConstructionCatalog catalog,
    IConstructionSkillService construction, KitchenSupplies kitchen)
{
    internal IConstructionCatalog Catalog => catalog;
    public int HousePrice => construction.HousePrice;

    public void OfferSupplies(ICharacter clicker, IGameObject target, ConstructionFurnitureDefinition furnishing, int offset = 0)
    {
        if (houses.FindInstalledFurniture(clicker, target)?.Key != furnishing.Key)
            return;

        var supplies = kitchen.GetItems(furnishing, target.Id);
        var options = supplies.Select(itemId =>
            ($"Take {kitchen.ItemName(itemId)}", (Action)(() =>
            {
                if (houses.FindInstalledFurniture(clicker, target)?.Key == furnishing.Key)
                    kitchen.Take(clicker, furnishing, itemId, target.Id);
            })));
        OfferPage(clicker, target, options, supplies.Count, offset, next => OfferSupplies(clicker, target, furnishing, next));
    }

    public void OfferCostumeStorage(ICharacter clicker, IGameObject target, ConstructionFurnitureDefinition furnishing, int offset = 0)
    {
        if (houses.FindInstalledFurniture(clicker, target)?.Key != furnishing.Key)
            return;

        var stored = houses.FindStoredCostumeItems(clicker, target);
        if (stored.Count == 0)
        {
            clicker.SendChatMessage("There is nothing stored in here.");
            return;
        }

        var names = stored.Select(itemId => (ItemId: itemId, Name: kitchen.ItemName(itemId))).ToArray();
        var duplicateNames = names.GroupBy(entry => entry.Name, StringComparer.Ordinal).Where(group => group.Count() > 1)
            .Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var options = names.Select(entry =>
            (duplicateNames.Contains(entry.Name) ? $"Withdraw {entry.Name} (#{entry.ItemId})" : $"Withdraw {entry.Name}", (Action)(() =>
            {
                if (houses.FindInstalledFurniture(clicker, target)?.Key == furnishing.Key)
                    houses.QueueWithdrawCostumeItem(clicker, target, entry.ItemId);
            })));
        OfferPage(clicker, target, options, stored.Count, offset, next => OfferCostumeStorage(clicker, target, furnishing, next));
    }

    public void OfferRooms(ICharacter clicker, IGameObject target, PlayerOwnedHouseAction action, IReadOnlyList<HouseRoomOption> rooms, int offset = 0)
    {
        if (rooms.Count == 0)
        {
            clicker.SendChatMessage("No rooms fit here at your current plot size.");
            return;
        }

        var needsStairMaterials = action == BuildRoom && houses.FindInstalledFurniture(clicker, target)?.IsSpiralStaircase == true;
        var choices = rooms.Select(room => (Label(room, action, needsStairMaterials),
            (Action)(() => houses.QueueRoomAction(clicker, target, action, room))));
        OfferPage(clicker, target, choices, rooms.Count, offset, next => OfferRooms(clicker, target, action, rooms, next));
    }

    private string Label(HouseRoomOption option, PlayerOwnedHouseAction action, bool needsStairMaterials)
    {
        var room = catalog.Rooms.Single(room => room.Key == new ConstructionRoomKey(option.RoomKey));
        var name = option.Floor switch
        {
            1 => $"{room.Name} upstairs",
            -1 => $"{room.Name} downstairs",
            _ => room.Name
        };
        var materials = needsStairMaterials ? " + staircase materials" : "";
        return action == RemoveRoom ? $"{name} ({option.X}, {option.Y})" :
            $"{name}, {option.Rotation * 90}° (level {room.RequiredLevel}, {room.CoinCost} coins{materials})";
    }

    public void OfferFurniture(ICharacter clicker, IGameObject target, PlayerOwnedHouseAction action,
        IReadOnlyList<ConstructionFurnitureDefinition> choices)
    {
        if (choices.Count <= InteractiveDialogueScript.MaximumProducts)
        {
            ShowProducts(clicker, target, action, choices);
            return;
        }

        var categories = choices
            .GroupBy(recipe => recipe.HotspotGroup)
            .SelectMany(group =>
            {
                var pages = group.Chunk(InteractiveDialogueScript.MaximumProducts).ToArray();
                return pages.Select((page, index) => (
                    pages.Length == 1 ? ProductCategory(group.Key) : $"{ProductCategory(group.Key)} ({index + 1}/{pages.Length})",
                    (Action)(() => ShowProducts(clicker, target, action, page, refreshChoices: true))));
            }).ToArray();
        OfferPage(clicker, target, categories, categories.Length, 0,
            next => OfferProductGroups(clicker, target, action, categories, next));
    }

    private static string ProductCategory(ConstructionFurnitureGroup group) => group switch
    {
        var value when value == ConstructionFurnitureGroup.Chair => "Parlour chairs",
        var value when value == ConstructionFurnitureGroup.KitchenTable => "Kitchen tables",
        var value when value == ConstructionFurnitureGroup.KitchenShelf => "Kitchen shelves",
        var value when value == ConstructionFurnitureGroup.KitchenBarrel => "Kitchen barrels",
        var value when value == ConstructionFurnitureGroup.DiningTable => "Dining tables",
        var value when value == ConstructionFurnitureGroup.DiningBench => "Dining benches",
        var value when value == ConstructionFurnitureGroup.Bookcase => "Bookcases",
        var value when value == ConstructionFurnitureGroup.CapeRack => "Cape racks",
        var value when value == ConstructionFurnitureGroup.FancyDressBox => "Fancy dress boxes",
        var value when value == ConstructionFurnitureGroup.ArmourCase => "Armour cases",
        var value when value == ConstructionFurnitureGroup.MagicWardrobe => "Magic wardrobes",
        var value when value == ConstructionFurnitureGroup.ToyBox => "Toy boxes",
        var value when value == ConstructionFurnitureGroup.TreasureChest => "Treasure chests",
        var value when value == ConstructionFurnitureGroup.Wardrobe => "Wardrobes",
        var value when value == ConstructionFurnitureGroup.Dresser => "Dressers",
        var value when value == ConstructionFurnitureGroup.Clock => "Clocks",
        _ => group.Value
    };

    private void OfferProductGroups(ICharacter clicker, IGameObject target, PlayerOwnedHouseAction action,
        IReadOnlyList<(string Text, Action Run)> choices, int offset = 0)
    {
        if (houses.FindFurnitureChoices(clicker, target, action).Count == 0)
            return;

        OfferPage(clicker, target, choices, choices.Count, offset, next => OfferProductGroups(clicker, target, action, choices, next));
    }

    private static void OfferPage(ICharacter clicker, IGameObject target, IEnumerable<(string Text, Action Run)> choices,
        int count, int offset, Action<int> openPage, string cancel = "Cancel")
    {
        const int pageSize = 3;
        var page = choices.Skip(offset).Take(pageSize).ToList();
        if (count > pageSize)
        {
            var next = offset + pageSize < count ? offset + pageSize : 0;
            page.Add((next == 0 ? "First page" : "Next page", () => openPage(next)));
        }

        OfferChoices(clicker, target, page, cancel);
    }

    private void ShowProducts(ICharacter clicker, IGameObject target, PlayerOwnedHouseAction action,
        IReadOnlyList<ConstructionFurnitureDefinition> recipes, bool refreshChoices = false)
    {
        IReadOnlyList<ConstructionFurnitureDefinition> visibleRecipes = recipes;
        if (refreshChoices)
        {
            var availableKeys = houses.FindFurnitureChoices(clicker, target, action).Select(recipe => recipe.Key).ToHashSet();
            visibleRecipes = recipes.Where(recipe => availableKeys.Contains(recipe.Key)).ToArray();
        }

        if (visibleRecipes.Count == 0)
            return;

        var dialogue = clicker.ServiceProvider.GetRequiredService<InteractiveDialogueScript>();
        dialogue.ProductIds = visibleRecipes.Select(recipe => recipe.PreviewItemId).ToArray();
        dialogue.Options = InteractiveDialogueOptions.Make;
        dialogue.Info = action switch
        {
            UpgradeFurniture => "Choose an upgrade.",
            MakeFlatpack => "Choose a flatpack to make.",
            _ => "Choose what to build."
        };
        var accepted = false;
        dialogue.PerformMakeProductCallback = (productId, count) =>
        {
            var selectedRecipe = visibleRecipes.FirstOrDefault(recipe => recipe.PreviewItemId == productId);
            if (!accepted && count == 1 && selectedRecipe is not null)
            {
                accepted = true;
                if (action == BuildFurniture && selectedRecipe.Content.DownstairsObjectId > 0 && !selectedRecipe.IsSpiralStaircase)
                {
                    OfferChoices(clicker, target,
                    [
                        ("Build stairs up", () => houses.QueueFurnitureChoice(clicker, target, action, selectedRecipe.Key)),
                        ("Build stairs down", () => houses.QueueFurnitureChoice(clicker, target, action, selectedRecipe.Key, descends: true))
                    ]);
                }
                else
                    houses.QueueFurnitureChoice(clicker, target, action, selectedRecipe.Key);
            }
            return true;
        };
        dialogue.SetMaxCount(1, false);
        dialogue.SetCurrentCount(1, false);
        InteractiveDialogueScript.OpenInteractiveDialogue(clicker, dialogue);
    }

    public void Offer(ICharacter clicker, IGameObject target, params (string Text, PlayerOwnedHouseAction Action)[] options) =>
        OfferChoices(clicker, target, options.Select(option => (option.Text, (Action)(() => houses.QueueAction(clicker, target, option.Action)))));

    public void OfferLeave(ICharacter clicker, IGameObject target)
    {
        var roomOptions = houses.FindRoomOptions(clicker, target, RemoveRoom);
        if (roomOptions.Count == 0)
        {
            houses.QueueAction(clicker, target, Leave);
            return;
        }

        OfferChoices(clicker, target, [("Leave your house", () => houses.QueueAction(clicker, target, Leave)),
            ("Remove a room", () => OfferRooms(clicker, target, RemoveRoom, roomOptions))]);
    }

    internal static void OfferChoices(ICharacter clicker, IGameObject target, IEnumerable<(string Text, Action Run)> options,
        string cancel = "Cancel")
    {
        var choices = options.ToArray();
        if (choices.Length > 4)
        {
            void OpenChoicePage(int offset) => OfferPage(clicker, target, choices, choices.Length, offset, OpenChoicePage, cancel);
            OpenChoicePage(0);
            return;
        }

        var dialogue = clicker.ServiceProvider.GetRequiredService<DefaultDialogueScript>();
        if (!clicker.Widgets.OpenDialogue(dialogue, false, target))
            return;

        var open = true;
        dialogue.AttachDialogueOptionClickHandler(cancel, (_, _) =>
        {
            open = false;
            clicker.Widgets.CloseChatboxOverlay();
            return false;
        });
        foreach (var (text, run) in choices)
        {
            dialogue.AttachDialogueOptionClickHandler(text, (_, _) =>
            {
                if (!open)
                    return false;

                open = false;
                clicker.Widgets.CloseChatboxOverlay();
                run();
                return false;
            });
        }
        dialogue.DefaultOptionDialogue([..choices.Select(option => option.Text), cancel]);
    }
}
