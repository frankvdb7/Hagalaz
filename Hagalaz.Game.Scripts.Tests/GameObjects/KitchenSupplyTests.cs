using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Skills.Construction;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.GameObjects;

[TestClass]
public sealed class KitchenSupplyTests
{
    [TestMethod]
    public void BarrelFillsAHouseGlassOnlyWhenTheBarrelIsInstalled()
    {
        var (owner, inventory) = CreateInventory();
        var glass = NewItem(7742);
        var drink = NewItem(7754);
        inventory.Items.GetInstanceSlot(glass).Returns(4);
        var builder = BuilderFor(drink);
        var barrel = Substitute.For<IGameObject>();
        barrel.Id.Returns(13573);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.KitchenContent.Returns(ConstructionTestData.KitchenContent);
        catalog.Furniture.Returns([]);
        var kitchen = new KitchenSupplies(builder, Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
        var script = new HouseKitchenObject(interaction, new WaterContainerFiller(builder), kitchen,
            new HouseTea(houses, builder, NullLogger<HouseTea>.Instance, catalog));
        script.Initialize(barrel);

        Assert.IsFalse(script.UseItemOnGameObject(glass, owner));
        inventory.DidNotReceive().ReplaceItem(Arg.Any<int>(), Arg.Any<IItem>());
        houses.FindInstalledFurniture(owner, barrel).Returns(Recipe("ChefsDelightBarrel", 13573, "KitchenBarrel",
            new ConstructionFurnitureContent([], BarrelDrinkId: 7754)));

        Assert.IsTrue(script.UseItemOnGameObject(glass, owner));
        inventory.Received(1).ReplaceItem(4, drink);
    }

    [TestMethod]
    public void LarderTierControlsSuppliesAndAFullInventoryKeepsTheItemOut()
    {
        var (owner, inventory) = CreateInventory();
        var cheese = NewItem(1985);
        var catalog = ConstructionTestData.CreateCatalog();
        var service = new KitchenSupplies(BuilderFor(cheese), Substitute.For<IItemService>(), catalog);
        var wooden = Recipe("WoodenLarder", 13565, "KitchenLarder", new ConstructionFurnitureContent([7738, 1927]));
        var teak = Recipe("TeakLarder", 13567, "KitchenLarder", new ConstructionFurnitureContent([7738, 1927, 1944, 1933, 1942, 1550, 1957, 1985]));

        service.Take(owner, wooden, cheese.Id);
        inventory.DidNotReceive().AddItem(Arg.Any<IItem>());
        service.Take(owner, teak, cheese.Id);

        inventory.Received(1).AddItem(cheese);
        owner.Received(1).SendChatMessage("You don't have enough room in your inventory.");
    }

    [TestMethod]
    public void WorkshopToolsCanBeTakenOnlyFromTheRackThatSuppliesThem()
    {
        var (owner, inventory) = CreateInventory();
        var knife = NewItem(946);
        var supplies = new KitchenSupplies(BuilderFor(knife), Substitute.For<IItemService>(), ConstructionTestData.CreateCatalog());
        var store = Recipe("ToolStore2", 13699, "ToolStore", new ConstructionFurnitureContent([],
            ToolStorePieces: [new(13699, [8794, 2347]), new(13700, [946, 1925])]));

        supplies.Take(owner, store, knife.Id, 13699);
        inventory.DidNotReceive().AddItem(Arg.Any<IItem>());
        supplies.Take(owner, store, knife.Id, 13700);

        inventory.Received(1).AddItem(knife);
    }

    [TestMethod]
    public void DrinkingChefsDelightInTheHouseBoostsCookingAndReturnsTheGlass()
    {
        var (owner, inventory) = CreateInventory();
        var glass = NewItem(7742);
        var drink = NewItem(7754);
        inventory.Items.GetInstanceSlot(drink).Returns(3);
        var stats = Substitute.For<ICharacterStatistics>();
        owner.Statistics.Returns(stats);
        stats.LevelForExperience(StatisticsConstants.Cooking).Returns(80);
        owner.EventManager.SendEvent(Arg.Any<EatAllowEvent>()).Returns(true);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = ConstructionTestData.CreateCatalog();
        var builder = BuilderFor(glass);
        var script = new HouseKitchenItem(houses, builder, new HouseTea(houses, builder, NullLogger<HouseTea>.Instance, catalog), catalog);

        script.ItemClickedInInventory(ComponentClickType.LeftClick, drink, owner);
        inventory.DidNotReceive().ReplaceItem(Arg.Any<int>(), Arg.Any<IItem>());
        houses.IsInHouse(owner).Returns(true);
        script.ItemClickedInInventory(ComponentClickType.LeftClick, drink, owner);

        inventory.Received(1).ReplaceItem(3, glass);
        stats.Received(1).HealSkill(StatisticsConstants.Cooking, 85, 5);
        Assert.IsInstanceOfType<IHouseSupplyItemScript>(script);
        Assert.IsFalse(script.CanTradeItem(drink, owner));
    }

    [TestMethod]
    public void DataConfiguredBarrelDrinkUsesItsConfiguredEffect()
    {
        const int drinkId = 50000;
        var (owner, inventory) = CreateInventory();
        var glass = NewItem(7742);
        var drink = NewItem(drinkId);
        inventory.Items.GetInstanceSlot(drink).Returns(3);
        var stats = Substitute.For<ICharacterStatistics>();
        owner.Statistics.Returns(stats);
        stats.LevelForExperience(StatisticsConstants.Mining).Returns(45);
        owner.EventManager.SendEvent(Arg.Any<EatAllowEvent>()).Returns(true);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        houses.IsInHouse(owner).Returns(true);
        var catalog = ConstructionTestData.CreateCatalog();
        catalog.KitchenContent.Returns(ConstructionTestData.KitchenContent with
        {
            Drinks = ConstructionTestData.KitchenContent.Drinks.Add(
                new ConstructionDrinkDefinition(drinkId, 7742, StatisticsConstants.Mining, FlatBoost: 2, Healing: 7))
        });
        var builder = BuilderFor(glass);
        var script = new HouseKitchenItem(houses, builder, new HouseTea(houses, builder, NullLogger<HouseTea>.Instance, catalog), catalog);

        script.ItemClickedInInventory(ComponentClickType.LeftClick, drink, owner);

        inventory.Received(1).ReplaceItem(3, glass);
        stats.Received(1).HealLifePoints(7, Arg.Any<int>());
        stats.Received(1).HealSkill(StatisticsConstants.Mining, 47, 2);
    }

    private static ConstructionFurnitureDefinition Recipe(string key, int objectId, string group, ConstructionFurnitureContent? content = null) =>
        ConstructionTestDefinitions.Furniture(key, objectId, 8239, 7, [new(960, 3)], [], 0, 2347, 8794, 87, group, Content: content);

    private static (ICharacter Owner, IInventoryContainer Inventory) CreateInventory()
    {
        var owner = Substitute.For<ICharacter>();
        var inventory = Substitute.For<IInventoryContainer>();
        owner.Inventory.Returns(inventory);
        inventory.Items.Returns(Substitute.For<IReadOnlyItemContainer>());
        return (owner, inventory);
    }

    private static IItem NewItem(int id)
    {
        var item = Substitute.For<IItem>();
        item.Id.Returns(id);
        item.Name.Returns("Kitchen item");
        return item;
    }

    private static IItemBuilder BuilderFor(IItem item)
    {
        var builder = Substitute.For<IItemBuilder>();
        var itemId = Substitute.For<IItemId>();
        var build = Substitute.For<IItemOptional>();
        builder.Create().Returns(itemId);
        itemId.WithId(item.Id).Returns(build);
        build.Build().Returns(item);
        return builder;
    }
}
