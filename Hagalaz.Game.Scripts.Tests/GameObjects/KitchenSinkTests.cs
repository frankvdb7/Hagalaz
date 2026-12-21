using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Skills.Construction;
using Hagalaz.Game.Scripts.Skills.Cooking;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.GameObjects;

[TestClass]
public sealed class KitchenSinkTests
{
    [TestMethod]
    public void MatchingStoveOutsideTheActiveHouseDoesNotStartHouseCooking()
    {
        var target = Substitute.For<IGameObject>();
        target.Id.Returns(13533);
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.Furniture.Returns([
            ConstructionTestDefinitions.Furniture("SmallOven", 13533, 8219, 24, [new(2353, 4)], [], 0, 2347, 8794, 80, "KitchenStove")
        ]);
        catalog.KitchenContent.Returns(ConstructionTestData.KitchenContent);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var builder = Substitute.For<IItemBuilder>();
        var kitchen = new KitchenSupplies(builder, Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
        var script = new HouseKitchenObject(interaction, new WaterContainerFiller(builder), kitchen,
            new HouseTea(houses, builder, NullLogger<HouseTea>.Instance, catalog));
        script.Initialize(target);
        var cooking = Substitute.For<ICookingService>();
        var used = Substitute.For<IItem>();
        used.ItemScript.Returns(new RawFood(cooking));

        Assert.IsFalse(script.UseItemOnGameObject(used, Substitute.For<ICharacter>()));
        Assert.IsEmpty(cooking.ReceivedCalls());
    }

    [TestMethod]
    [DataRow(229, 227)]
    [DataRow(1923, 1921)]
    [DataRow(1925, 1929)]
    [DataRow(1935, 1937)]
    [DataRow(7688, 7690)]
    public void UsingAnEmptyContainerOnABuiltSinkFillsTheSameInventorySlot(int emptyId, int filledId)
    {
        var empty = Substitute.For<IItem>();
        empty.Id.Returns(emptyId);
        empty.Name.Returns("Container");
        var filled = Substitute.For<IItem>();
        filled.Id.Returns(filledId);
        var builder = Substitute.For<IItemBuilder>();
        var chooseId = Substitute.For<IItemId>();
        var build = Substitute.For<IItemOptional>();
        builder.Create().Returns(chooseId);
        chooseId.WithId(filledId).Returns(build);
        build.Build().Returns(filled);
        var character = Substitute.For<ICharacter>();
        var inventory = Substitute.For<IInventoryContainer>();
        var inventoryItems = Substitute.For<IReadOnlyItemContainer>();
        character.Inventory.Returns(inventory);
        inventory.Items.Returns(inventoryItems);
        inventoryItems.GetInstanceSlot(empty).Returns(-1, 4);

        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.KitchenContent.Returns(ConstructionTestData.KitchenContent);
        var recipe = ConstructionTestDefinitions.Furniture("PumpAndDrain", 13559, 8230, 7, [new(2353, 5)], [], 0, 2347, 8794, 100, "KitchenSink");
        catalog.Furniture.Returns([recipe]);
        var sink = Substitute.For<IGameObject>();
        sink.Id.Returns(13559);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var kitchen = new KitchenSupplies(builder, Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
        var script = new HouseKitchenObject(interaction, new WaterContainerFiller(builder), kitchen,
            new HouseTea(houses, builder, NullLogger<HouseTea>.Instance, catalog));
        script.Initialize(sink);

        Assert.IsFalse(script.UseItemOnGameObject(empty, character));
        inventoryItems.DidNotReceive().GetInstanceSlot(empty);
        houses.FindInstalledFurniture(character, sink).Returns(recipe);
        Assert.IsFalse(script.UseItemOnGameObject(empty, character));
        Assert.IsTrue(script.UseItemOnGameObject(empty, character));
        inventory.Received(1).ReplaceItem(4, filled);
    }

    [TestMethod]
    public void SinkFillsAndBoilsTheConfiguredKettleItems()
    {
        const int emptyKettleId = 50000;
        const int fullKettleId = 50001;
        const int hotKettleId = 50002;
        var catalog = ConstructionTestData.CreateCatalog();
        catalog.KitchenContent.Returns(ConstructionTestData.KitchenContent with
        {
            Tea = ConstructionTestData.KitchenContent.Tea with
            {
                KettleItemId = emptyKettleId,
                FullKettleItemId = fullKettleId,
                HotKettleItemId = hotKettleId,
                BoilTicks = 1
            }
        });
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        houses.IsInHouse(Arg.Any<ICharacter>()).Returns(true);
        var sink = Substitute.For<IGameObject>();
        sink.Id.Returns(13559);
        var stove = Substitute.For<IGameObject>();
        var sinkRecipe = ConstructionTestDefinitions.Furniture("PumpAndDrain", 13559, 8230, 7, [new(2353, 5)], [], 0, 2347, 8794, 100, "KitchenSink");
        var stoveRecipe = ConstructionTestDefinitions.Furniture("FirepitWithHook", 13529, 8217, 11, [new(2353, 2)], [], 0, 2347, 8794, 60,
            "KitchenStove", Content: new ConstructionFurnitureContent([], SupportsKettle: true));
        houses.FindInstalledFurniture(Arg.Any<ICharacter>(), sink).Returns(sinkRecipe);
        houses.FindInstalledFurniture(Arg.Any<ICharacter>(), stove).Returns(stoveRecipe);

        var inventory = new ComposedTestContainer(4);
        var kettle = ComposedTestContainer.CreateTestItem(emptyKettleId);
        inventory.SetItem(0, kettle);
        var character = Substitute.For<ICharacter>();
        character.Inventory.Returns(inventory);
        ITaskItem? queued = null;
        character.When(value => value.QueueTask(Arg.Any<ITaskItem>())).Do(call => queued = call.Arg<ITaskItem>());

        var items = new TestItemBuilder(ComposedTestContainer.CreateTestItem);
        var tea = new HouseTea(houses, items, NullLogger<HouseTea>.Instance, catalog);
        var kitchen = new KitchenSupplies(items, Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
        var script = new HouseKitchenObject(interaction, new WaterContainerFiller(items), kitchen, tea);
        script.Initialize(sink);

        Assert.IsTrue(script.UseItemOnGameObject(kettle, character));
        Assert.AreEqual(fullKettleId, inventory.Items[0]?.Id);
        var fullKettle = inventory.Items[0]!;
        Assert.IsTrue(tea.TryBoil(character, stove, fullKettle));
        Assert.IsNotNull(queued);
        queued.Tick();

        Assert.AreEqual(hotKettleId, inventory.Items[0]?.Id);
    }

    [TestMethod]
    public void GenericWaterFillDoesNotUseConstructionKettleIdentities()
    {
        var kettle = Substitute.For<IItem>();
        kettle.Id.Returns(7688);

        Assert.IsFalse(new WaterContainerFiller(Substitute.For<IItemBuilder>())
            .TryFill(kettle, Substitute.For<ICharacter>(), "the well"));
    }
}
