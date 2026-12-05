using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Dialogues.Generic;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Model.Widgets;
using Hagalaz.Game.Scripts.Skills.Cooking;
using Hagalaz.Game.Scripts.Skills.Firemaking;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Skills.Construction;

[GameObjectScriptMetaData([15478, 13405, 15313, 15314, 15410, 15411, 15412, 15418, 15267, 13581, 13582, 13583, 13584, 13585, 13586, 13587, 15439, 13704, 13705, 13706, 13707, 13708,
    15398, 15402, 15403, 15405, 13528, 13529, 13531, 13533, 13536, 13539, 13542, 13565, 13566, 13567, 13574, 13575, 13576, 13577, 13578, 13579,
    15399, 15400, 15401, 15404, 13545, 13546, 13547, 13548, 13549, 13550, 13551, 13552, 13553, 13554, 13555, 13556, 13557, 13558,
    13559, 13561, 13563, 13568, 13569, 13570, 13571, 13572, 13573,
    15298, 15299, 15300, 15301, 15302, 15304, 13293, 13294, 13295, 13296, 13297, 13298, 13299, 13300, 13301, 13302, 13303, 13304, 13305, 13306,
    13307, 13308, 13309, 13603, 13604, 13605, 13609, 13611, 13613,
    15413, 15414, 15415, 15416, 15419, 13588, 13589, 13590, 13591, 13592, 13593, 13594, 13595, 13596, 13597, 13598, 13599])]
public sealed class HouseObject(IPlayerOwnedHouseService houses, IConstructionCatalog catalog, IConstructionSkillService construction,
    WaterContainerFiller water, KitchenSupplies kitchen, HouseTea tea) : GameObjectScript
{
    private const int FireplaceLog = 1511;
    private const int FireplaceExperience = 80;
    private const int FireplaceBurnTicks = 50;
    private RsTask? _fireplaceBurnout;

    protected override void Initialize() { }

    public override void OnDestroy() => _fireplaceBurnout?.Cancel();

    public override void OnCharacterClickPerform(ICharacter clicker, GameObjectClickType clickType)
    {
        var action = houses.FindAction(clicker, Owner, clickType);
        switch (action)
        {
            case BuyHouse:
                Offer(clicker, ($"Buy a house for {construction.HousePrice:N0} coins", BuyHouse));
                break;
            case Enter:
                Offer(clicker, ("Enter your house", Enter), ("Enter in building mode", EnterBuildingMode));
                break;
            case BuildRoom:
                OfferRooms(clicker, Owner, BuildRoom, houses.FindRoomOptions(clicker, Owner, BuildRoom));
                break;
            case BuildFurniture:
            case UpgradeFurniture:
            case MakeFlatpack:
                OfferFurniture(clicker, action.Value);
                break;
            case RemoveFurniture:
                Offer(clicker, ("Remove this furniture", RemoveFurniture));
                break;
            case Leave:
                var target = Owner;
                var roomOptions = houses.FindRoomOptions(clicker, target, RemoveRoom);
                if (roomOptions.Count == 0)
                    houses.Confirm(clicker, target, Leave);
                else
                    OfferChoices(clicker, target, [("Leave your house", () => houses.Confirm(clicker, target, Leave)),
                        ("Remove a room", () => OfferRooms(clicker, target, RemoveRoom, roomOptions))]);
                break;
            default:
                if (clickType == GameObjectClickType.Option1Click && houses.FindInstalledFurniture(clicker, Owner) is { } furnishing)
                {
                    if (TryLightFireplace(clicker, furnishing))
                        return;

                    if (furnishing.HotspotGroup == "DiningBench")
                    {
                        new DiningBenchSeat(Owner).Sit(clicker);
                        return;
                    }

                    if (kitchen.GetItems(furnishing).Count > 0)
                    {
                        OfferSupplies(clicker, Owner, furnishing);
                        return;
                    }
                }

                base.OnCharacterClickPerform(clicker, clickType);
                break;
        }
    }

    public override bool UseItemOnGameObject(IItem used, ICharacter character)
    {
        if (used.Id is FireplaceLog or FiremakingConstants.Tinderbox &&
            houses.FindInstalledFurniture(character, Owner) is { } fireplace &&
            TryLightFireplace(character, fireplace, used.Id == FireplaceLog ? used : null))
            return true;

        if (used.Id == KitchenSupplies.BeerGlass)
            return houses.FindInstalledFurniture(character, Owner) is { } barrel && kitchen.TryFillGlass(character, barrel, used);

        if (used.Id == HouseTea.FullKettle)
            return tea.TryBoil(character, Owner, used);

        if (used.ItemScript is RawFood food && catalog.Furniture.Any(recipe => recipe.ObjectId == Owner.Id && recipe.HotspotGroup == "KitchenStove"))
            return food.TryCookFood(character, Owner, used);

        if (catalog.Furniture.Any(recipe => recipe.ObjectId == Owner.Id && recipe.HotspotGroup == "KitchenSink") &&
            water.TryFill(used, character, "the sink"))
            return true;

        var recipe = catalog.Furniture.FirstOrDefault(recipe => recipe.FlatpackItemId != 0 && recipe.FlatpackItemId == used.Id);
        if (recipe is null || !houses.FindFurnitureProducts(character, Owner, BuildFurniture).Contains(recipe.PreviewItemId))
            return base.UseItemOnGameObject(used, character);

        houses.Confirm(character, Owner, InstallFlatpack, used.Id);
        return true;
    }

    private bool TryLightFireplace(ICharacter character, ConstructionFurnitureDefinition furnishing, IItem? selectedLog = null)
    {
        if (furnishing.HotspotGroup != "Fireplace")
            return false;

        var unlitId = Owner.Id;
        var litId = unlitId switch
        {
            13609 => 13610,
            13611 => 13612,
            13613 => 13614,
            _ => 0
        };
        if (litId == 0)
            return false;

        var inventory = character.Inventory;
        if (inventory.Items.GetById(FiremakingConstants.Tinderbox) is null)
        {
            character.SendChatMessage("You need a tinderbox to light the fireplace.");
            return true;
        }

        var log = selectedLog ?? inventory.Items.GetById(FireplaceLog);
        if (log is null)
        {
            character.SendChatMessage("You need regular logs to light the fireplace.");
            return true;
        }

        var objects = character.ServiceProvider.GetRequiredService<IGameObjectService>();
        var scheduler = character.ServiceProvider.GetRequiredService<IRsTaskService>();
        if (!inventory.TryRemoveItemExact(log))
            return true;

        character.FaceLocation(Owner.Location, Owner.SizeX, Owner.SizeY);
        character.QueueAnimation(Animation.Create(733));
        SetFireplaceObject(litId);
        character.Statistics.AddExperience(StatisticsConstants.Firemaking, FireplaceExperience);
        character.SendChatMessage("You light the fireplace.");
        _fireplaceBurnout = new RsTask(() =>
        {
            _fireplaceBurnout = null;
            SetFireplaceObject(unlitId);
        }, FireplaceBurnTicks);
        scheduler.Schedule(_fireplaceBurnout);
        return true;

        void SetFireplaceObject(int id) =>
            objects.UpdateGameObject(new GameObjectUpdate { Instance = Owner, Id = id, Rotation = Owner.Rotation });
    }

    private void OfferSupplies(ICharacter clicker, IGameObject target, ConstructionFurnitureDefinition furnishing, int offset = 0)
    {
        const int pageSize = 3;
        var supplies = kitchen.GetItems(furnishing);
        if (houses.FindInstalledFurniture(clicker, target)?.Key != furnishing.Key)
            return;

        var options = supplies.Skip(offset).Take(pageSize).Select(itemId =>
            ($"Take {kitchen.ItemName(itemId)}", (Action)(() =>
            {
                if (houses.FindInstalledFurniture(clicker, target)?.Key == furnishing.Key)
                    kitchen.Take(clicker, furnishing, itemId);
            }))).ToList();
        if (supplies.Count > pageSize)
        {
            var next = offset + pageSize < supplies.Count ? offset + pageSize : 0;
            options.Add((next == 0 ? "First page" : "Next page", () => OfferSupplies(clicker, target, furnishing, next)));
        }

        OfferChoices(clicker, target, options);
    }

    private void OfferRooms(ICharacter clicker, IGameObject target, PlayerOwnedHouseAction action, IReadOnlyList<HouseRoomOption> rooms, int offset = 0)
    {
        if (rooms.Count == 0)
        {
            clicker.SendChatMessage("No rooms fit here at your current plot size.");
            return;
        }

        const int pageSize = 3;
        var choices = rooms.Skip(offset).Take(pageSize)
            .Select(room => (Label(room, action), (Action)(() => houses.ConfirmRoom(clicker, target, action, room)))).ToList();
        if (rooms.Count > pageSize)
        {
            var next = offset + pageSize < rooms.Count ? offset + pageSize : 0;
            choices.Add((next == 0 ? "First page" : "Next page", () => OfferRooms(clicker, target, action, rooms, next)));
        }

        OfferChoices(clicker, target, choices);
    }

    private string Label(HouseRoomOption option, PlayerOwnedHouseAction action)
    {
        var room = catalog.Rooms.Single(room => room.Key == option.RoomKey);
        return action == RemoveRoom ? $"{room.Name} ({option.X}, {option.Y})" :
            $"{room.Name}, {option.Rotation * 90}° (level {room.RequiredLevel}, {room.CoinCost} coins)";
    }

    private void OfferFurniture(ICharacter clicker, PlayerOwnedHouseAction action)
    {
        var target = Owner;
        var products = houses.FindFurnitureProducts(clicker, target, action);
        if (products.Count <= InteractiveDialogueScript.MaximumProducts)
        {
            ShowProducts(clicker, target, action, products);
            return;
        }

        var choices = catalog.Furniture.Where(recipe => products.Contains(recipe.PreviewItemId))
            .GroupBy(recipe => recipe.HotspotGroup)
            .SelectMany(group =>
            {
                var pages = group.Select(recipe => recipe.PreviewItemId).Chunk(InteractiveDialogueScript.MaximumProducts).ToArray();
                return pages.Select((page, index) => (
                    pages.Length == 1 ? ProductCategory(group.Key) : $"{ProductCategory(group.Key)} ({index + 1}/{pages.Length})",
                    (Action)(() => ShowProducts(clicker, target, action, page))));
            }).ToArray();
        OfferProductGroups(clicker, target, action, choices);
    }

    private static string ProductCategory(string group) => group switch
    {
        "Chair" => "Parlour chairs",
        "KitchenTable" => "Kitchen tables",
        "KitchenBarrel" => "Kitchen barrels",
        "DiningTable" => "Dining tables",
        "DiningBench" => "Dining benches",
        "Bookcase" => "Bookcases",
        _ => group
    };

    private void OfferProductGroups(ICharacter clicker, IGameObject target, PlayerOwnedHouseAction action,
        IReadOnlyList<(string Text, Action Run)> choices, int offset = 0)
    {
        const int pageSize = 3;
        if (houses.FindFurnitureProducts(clicker, target, action).Count == 0)
            return;

        var page = choices.Skip(offset).Take(pageSize).ToList();
        if (choices.Count > pageSize)
        {
            var next = offset + pageSize < choices.Count ? offset + pageSize : 0;
            page.Add((next == 0 ? "First page" : "Next page", () => OfferProductGroups(clicker, target, action, choices, next)));
        }

        OfferChoices(clicker, target, page);
    }

    private void ShowProducts(ICharacter clicker, IGameObject target, PlayerOwnedHouseAction action, IReadOnlyList<int> products)
    {
        var available = houses.FindFurnitureProducts(clicker, target, action);
        var visible = products.Where(available.Contains).ToArray();
        if (visible.Length == 0)
            return;

        var dialogue = clicker.ServiceProvider.GetRequiredService<InteractiveDialogueScript>();
        dialogue.ProductIds = visible;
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
            if (!accepted && count == 1 && visible.Contains(productId))
            {
                accepted = true;
                houses.Confirm(clicker, target, action, productId);
            }
            return true;
        };
        dialogue.SetMaxCount(1, false);
        dialogue.SetCurrentCount(1, false);
        InteractiveDialogueScript.OpenInteractiveDialogue(clicker, dialogue);
    }

    private void Offer(ICharacter clicker, params (string Text, PlayerOwnedHouseAction Action)[] options)
    {
        var target = Owner;
        OfferChoices(clicker, target, options.Select(option => (option.Text, (Action)(() => houses.Confirm(clicker, target, option.Action)))));
    }

    private static void OfferChoices(ICharacter clicker, IGameObject target, IEnumerable<(string Text, Action Run)> options)
    {
        var dialogue = clicker.ServiceProvider.GetRequiredService<DefaultDialogueScript>();
        if (!clicker.Widgets.OpenDialogue(dialogue, false, target))
            return;

        var choices = options.ToArray();
        const string cancel = "Cancel";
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
