using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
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
            new ConstructionFurnitureDefinition("SmallOven", 13533, 8219, 24, [new(2353, 4)], [], 0, 2347, 8794, 80, "KitchenStove")
        ]);
        catalog.KitchenContent.Returns(ConstructionTestData.KitchenContent);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var builder = Substitute.For<IItemBuilder>();
        var script = new HouseObject(houses, catalog, Substitute.For<IConstructionSkillService>(), new WaterContainerFiller(builder),
            new KitchenSupplies(builder, Substitute.For<IItemService>(), catalog), new HouseTea(houses, builder, NullLogger<HouseTea>.Instance, catalog));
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
        var recipe = new ConstructionFurnitureDefinition("PumpAndDrain", 13559, 8230, 7, [new(2353, 5)], [], 0, 2347, 8794, 100, "KitchenSink");
        catalog.Furniture.Returns([recipe]);
        var sink = Substitute.For<IGameObject>();
        sink.Id.Returns(13559);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var script = new HouseObject(houses, catalog, Substitute.For<IConstructionSkillService>(),
            new WaterContainerFiller(builder), new KitchenSupplies(builder, Substitute.For<IItemService>(), catalog),
            new HouseTea(houses, builder, NullLogger<HouseTea>.Instance, catalog));
        script.Initialize(sink);

        Assert.IsFalse(script.UseItemOnGameObject(empty, character));
        inventoryItems.DidNotReceive().GetInstanceSlot(empty);
        houses.FindInstalledFurniture(character, sink).Returns(recipe);
        Assert.IsFalse(script.UseItemOnGameObject(empty, character));
        Assert.IsTrue(script.UseItemOnGameObject(empty, character));
        inventory.Received(1).ReplaceItem(4, filled);
    }
}
