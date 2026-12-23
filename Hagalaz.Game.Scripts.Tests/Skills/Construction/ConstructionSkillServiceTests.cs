using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Construction;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Tests.Skills.Construction;

[TestClass]
public sealed class ConstructionSkillServiceTests
{
    [TestMethod]
    public void FurnitureChoices_ApplyLevelPredecessorAndWorkbenchRulesForQueryAndExecution()
    {
        var catalog = Substitute.For<IConstructionCatalog>();
        var basicChair = ConstructionTestDefinitions.Furniture("BasicChair", 1001, 2001, 1, [new(1, 1)], [], 0, 1, 1, 10,
            "Chair", FlatpackItemId: 3001);
        var oakChair = ConstructionTestDefinitions.Furniture("OakChair", 1002, 2002, 5, [new(1, 1)], [], 0, 1, 1, 20,
            "Chair", PredecessorKey: "BasicChair");
        var workbench = ConstructionTestDefinitions.Furniture("Workbench", 1003, 2003, 1, [new(1, 1)], [], 0, 1, 1, 10,
            "Workbench", FlatpackLevelLimit: 5);
        var mahoganyChair = ConstructionTestDefinitions.Furniture("MahoganyChair", 1004, 2004, 5, [new(1, 1)], [], 0, 1, 1, 30,
            "Chair", FlatpackItemId: 3003);
        catalog.Furniture.Returns([basicChair, oakChair, workbench, mahoganyChair]);

        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        character.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(1);
        var service = new ConstructionSkillService(Substitute.For<IItemBuilder>(), NullLogger<ConstructionSkillService>.Instance, catalog);
        var chairHotspot = ConstructionTestDefinitions.Hotspot("Parlour", "Chair", "Chair", 1);
        var workbenchHotspot = ConstructionTestDefinitions.Hotspot("Workshop", "Workbench", "Workbench", 2);

        CollectionAssert.AreEqual(new[] { basicChair.Key }, service.FindFurnitureChoices(character, chairHotspot, null, BuildFurniture).Select(recipe => recipe.Key).ToArray());
        Assert.AreSame(basicChair, service.FindFurnitureChoice(character, chairHotspot, null, BuildFurniture, basicChair.Key));
        Assert.IsNull(service.FindFurnitureChoice(character, chairHotspot, null, BuildFurniture, oakChair.Key));
        Assert.IsEmpty(service.FindFurnitureChoices(character, chairHotspot, basicChair, UpgradeFurniture));
        CollectionAssert.AreEqual(new[] { basicChair.Key, mahoganyChair.Key }, service.FindFurnitureChoices(character, chairHotspot, null, InstallFlatpack).Select(recipe => recipe.Key).ToArray());
        CollectionAssert.AreEqual(new[] { basicChair.Key }, service.FindFurnitureChoices(character, workbenchHotspot, workbench, MakeFlatpack).Select(recipe => recipe.Key).ToArray());

        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(5);
        CollectionAssert.AreEqual(new[] { oakChair.Key }, service.FindFurnitureChoices(character, chairHotspot, basicChair, UpgradeFurniture).Select(recipe => recipe.Key).ToArray());
        CollectionAssert.AreEqual(new[] { basicChair.Key, mahoganyChair.Key }, service.FindFurnitureChoices(character, workbenchHotspot, workbench, MakeFlatpack).Select(recipe => recipe.Key).ToArray());
    }

    [TestMethod]
    [DataRow(4, 5, true)]
    [DataRow(5, 4, false)]
    public void AvailableRoomsUseEffectiveLevelForRoomRequirementsButPermanentLevelForProgression(
        int permanentLevel, int effectiveLevel, bool isAvailable)
    {
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.Rooms.Returns([ConstructionTestDefinitions.Room("Kitchen", "Kitchen", 5, 100, 1, 1)]);
        catalog.Progression.Returns(new ConstructionProgression(1000, 3, 10, [], []));
        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        character.Statistics.Returns(statistics);
        statistics.LevelForExperience(StatisticsConstants.Construction).Returns(permanentLevel);
        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(effectiveLevel);
        var service = new ConstructionSkillService(Substitute.For<IItemBuilder>(), NullLogger<ConstructionSkillService>.Instance, catalog);

        var rooms = service.FindAvailableRooms(character, 2, 2, 0);
        var availableRoom = service.FindAvailableRoom(character, 2, 2, 0, new ConstructionRoomKey("Kitchen"));

        Assert.AreEqual(isAvailable, rooms.Any(room => room.Key == new ConstructionRoomKey("Kitchen")));
        Assert.AreEqual(isAvailable, availableRoom is not null);
    }

    [TestMethod]
    [DataRow(BuildFurniture, true)]
    [DataRow(UpgradeFurniture, true)]
    [DataRow(InstallFlatpack, false)]
    public void CompleteFurniturePlacementAwardsExperienceOnlyForMaterialBuilds(PlayerOwnedHouseAction action, bool awardsExperience)
    {
        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        character.Statistics.Returns(statistics);
        var recipe = ConstructionTestDefinitions.Furniture("OakChair", 1002, 2002, 5, [new(1, 1)], [], 0, 1, 1, 20, "Chair");
        var service = new ConstructionSkillService(Substitute.For<IItemBuilder>(), NullLogger<ConstructionSkillService>.Instance,
            Substitute.For<IConstructionCatalog>());

        service.CompleteFurniturePlacement(character, recipe, action);

        if (awardsExperience)
            statistics.Received(1).AddExperience(StatisticsConstants.Construction, recipe.BaseExperience);
        else
            statistics.DidNotReceive().AddExperience(Arg.Any<int>(), Arg.Any<double>());
    }

    [TestMethod]
    public void FurniturePlacement_DebitsAndRewardsACommittedMaterialBuild()
    {
        var (service, character, inventory, statistics, recipe, builder) = CreateMaterialBuild();
        Give(inventory, builder, recipe.Ingredients.Single().ItemId, recipe.Ingredients.Single().Count);
        Give(inventory, builder, recipe.NailItemIds.Single(), recipe.NailCount);
        Give(inventory, builder, recipe.HammerItemId, 1);
        Give(inventory, builder, recipe.SawItemId, 1);
        var updatesBeforePayment = inventory.UpdateCount;

        Assert.IsTrue(service.TryPayForFurniturePlacement(character, recipe, BuildFurniture));
        Assert.AreEqual(0, inventory.Items.GetCountById(recipe.Ingredients.Single().ItemId));
        Assert.AreEqual(0, inventory.Items.GetCountById(recipe.NailItemIds.Single()));
        statistics.DidNotReceive().AddExperience(Arg.Any<int>(), Arg.Any<double>());

        service.CompleteFurniturePlacement(character, recipe, BuildFurniture);

        statistics.Received(1).AddExperience(StatisticsConstants.Construction, recipe.BaseExperience);
        Assert.AreEqual(updatesBeforePayment + 1, inventory.UpdateCount);
    }

    [TestMethod]
    public void FurniturePlacement_RollsBackMaterialsWhenTheNailRequirementIsNotMet()
    {
        var (service, character, inventory, _, recipe, builder) = CreateMaterialBuild();
        Give(inventory, builder, recipe.Ingredients.Single().ItemId, recipe.Ingredients.Single().Count);
        Give(inventory, builder, recipe.NailItemIds.Single(), recipe.NailCount - 1);
        Give(inventory, builder, recipe.HammerItemId, 1);
        Give(inventory, builder, recipe.SawItemId, 1);
        var updatesBeforePayment = inventory.UpdateCount;

        Assert.IsFalse(service.TryPayForFurniturePlacement(character, recipe, BuildFurniture));

        Assert.AreEqual(recipe.Ingredients.Single().Count, inventory.Items.GetCountById(recipe.Ingredients.Single().ItemId));
        Assert.AreEqual(recipe.NailCount - 1, inventory.Items.GetCountById(recipe.NailItemIds.Single()));
        Assert.AreEqual(updatesBeforePayment, inventory.UpdateCount);
    }

    [TestMethod]
    [DataRow(5331, true, false, 5331)]
    [DataRow(5333, false, false, 5333)]
    [DataRow(5333, true, true, 5331)]
    [DataRow(5340, true, true, 5339)]
    [DataRow(18682, true, true, 18682)]
    public void GardenPlanting_ConsumesOneBagAndWaterChargeAndRewardsBothSkills(int wateringCan, bool hasPlant, bool paid, int resultingCan)
    {
        var (service, character, inventory, statistics, _, builder) = CreateMaterialBuild();
        var recipe = ConstructionTestDefinitions.Furniture("GardenPlant", 13431, 8180, 1, [new(8431, 1)], [], 0,
            0, 0, 31, "GardenSmallPlant1", Content: new ConstructionFurnitureContent([], IsGardenPlant: true));
        Give(inventory, builder, wateringCan, 1);
        if (hasPlant)
            Give(inventory, builder, 8431, 1);

        Assert.AreEqual(paid, service.TryPayForFurniturePlacement(character, recipe, BuildFurniture));
        Assert.AreEqual(1, inventory.Items.GetCountById(resultingCan));
        if (resultingCan != wateringCan)
            Assert.AreEqual(0, inventory.Items.GetCountById(wateringCan));
        Assert.AreEqual(hasPlant && !paid ? 1 : 0, inventory.Items.GetCountById(8431));
        statistics.DidNotReceive().AddExperience(Arg.Any<int>(), Arg.Any<double>());

        if (paid)
        {
            service.CompleteFurniturePlacement(character, recipe, BuildFurniture);
            statistics.Received(1).AddExperience(StatisticsConstants.Construction, 31);
            statistics.Received(1).AddExperience(StatisticsConstants.Farming, 31);
        }
    }

    [TestMethod]
    public void KitchenFurniture_RequiresCookingLevelAndEveryIngredientBeforeCommitting()
    {
        var (service, character, inventory, _, _, builder) = CreateMaterialBuild();
        var recipe = ConstructionTestDefinitions.Furniture("FirepitWithHook", 13529, 8217, 11,
            [new(5755, 8), new(2353, 2)], [], 0, 2347, 8794, 60, "KitchenStove", RequiredCookingLevel: 54);
        Give(inventory, builder, 2347, 1);
        Give(inventory, builder, 8794, 1);
        Give(inventory, builder, 5755, 8);
        character.Statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(11);
        character.Statistics.GetSkillLevel(StatisticsConstants.Cooking).Returns(53);

        Assert.IsFalse(service.TryPayForFurniturePlacement(character, recipe, BuildFurniture));
        Assert.AreEqual(8, inventory.Items.GetCountById(5755));

        character.Statistics.GetSkillLevel(StatisticsConstants.Cooking).Returns(54);
        Assert.IsFalse(service.TryPayForFurniturePlacement(character, recipe, BuildFurniture));
        Assert.AreEqual(8, inventory.Items.GetCountById(5755));
        Assert.AreEqual(0, inventory.Items.GetCountById(2353));

        Give(inventory, builder, 2353, 2);
        Assert.IsTrue(service.TryPayForFurniturePlacement(character, recipe, BuildFurniture));
        Assert.AreEqual(0, inventory.Items.GetCountById(5755));
        Assert.AreEqual(0, inventory.Items.GetCountById(2353));
    }

    [TestMethod]
    public void TryMakeFlatpack_ConsumesMaterialsAndCreatesTheConfiguredOutput()
    {
        var (service, character, inventory, statistics, recipe, builder) = CreateMaterialBuild(flatpackItemId: 3001);
        Give(inventory, builder, recipe.Ingredients.Single().ItemId, recipe.Ingredients.Single().Count);
        Give(inventory, builder, recipe.NailItemIds.Single(), recipe.NailCount);
        Give(inventory, builder, recipe.HammerItemId, 1);
        Give(inventory, builder, recipe.SawItemId, 1);

        Assert.IsTrue(service.TryMakeFlatpack(character, recipe));

        Assert.AreEqual(1, inventory.Items.GetCountById(recipe.FlatpackItemId));
        Assert.AreEqual(0, inventory.Items.GetCountById(recipe.Ingredients.Single().ItemId));
        statistics.Received(1).AddExperience(StatisticsConstants.Construction, recipe.BaseExperience);
    }

    [TestMethod]
    public void InstallingAFlatpackConsumesOnlyTheFlatpackAndAwardsNoExperience()
    {
        var (service, character, inventory, statistics, recipe, builder) = CreateMaterialBuild(flatpackItemId: 3001);
        Give(inventory, builder, recipe.FlatpackItemId, 1);

        Assert.IsTrue(service.TryPayForFurniturePlacement(character, recipe, InstallFlatpack));
        service.CompleteFurniturePlacement(character, recipe, InstallFlatpack);

        Assert.AreEqual(0, inventory.Items.GetCountById(recipe.FlatpackItemId));
        statistics.DidNotReceive().AddExperience(Arg.Any<int>(), Arg.Any<double>());
    }

    [TestMethod]
    public void FlatpackWithoutOutputSpaceRestoresMaterialsAndAwardsNoExperience()
    {
        var (service, character, inventory, statistics, recipe, builder) = CreateMaterialBuild(flatpackItemId: 3001);
        inventory.SetItem(0, builder.Create().WithId(960).WithCount(10).Build());
        inventory.SetItem(1, builder.Create().WithId(1539).WithCount(10).Build());
        inventory.SetItem(2, builder.Create().WithId(recipe.HammerItemId).Build());
        inventory.SetItem(3, builder.Create().WithId(recipe.SawItemId).Build());
        for (var slot = 4; slot < 28; slot++)
            inventory.SetItem(slot, builder.Create().WithId(4000 + slot).Build());
        var updates = inventory.UpdateCount;

        Assert.IsFalse(service.TryMakeFlatpack(character, recipe));

        Assert.AreEqual(0, inventory.Items.FreeSlots);
        Assert.AreEqual(10, inventory.Items.GetCountById(960));
        Assert.AreEqual(10, inventory.Items.GetCountById(1539));
        Assert.AreEqual(0, inventory.Items.GetCountById(recipe.FlatpackItemId));
        Assert.AreEqual(updates, inventory.UpdateCount);
        statistics.DidNotReceive().AddExperience(Arg.Any<int>(), Arg.Any<double>());
    }

    [TestMethod]
    [DataRow(20, 20, true)]
    [DataRow(20, 21, false)]
    [DataRow(99, 99, true)]
    public void FlatpackSelectionEnforcesWorkbenchLimit(int benchLimit, int productLevel, bool available)
    {
        var catalog = Substitute.For<IConstructionCatalog>();
        var product = ConstructionTestDefinitions.Furniture("Chair", 1001, 2001, productLevel,
            [new(960, 2)], [], 0, 2347, 8794, 66, "Chair", FlatpackItemId: 3001);
        var bench = ConstructionTestDefinitions.Furniture("Bench", 1002, 2002, 17,
            [new(960, 5)], [], 0, 2347, 8794, 143, "Workbench", FlatpackLevelLimit: benchLimit);
        catalog.Furniture.Returns([product, bench]);
        var character = Substitute.For<ICharacter>();
        character.Statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(99);
        var service = new ConstructionSkillService(Substitute.For<IItemBuilder>(), NullLogger<ConstructionSkillService>.Instance, catalog);
        var hotspot = ConstructionTestDefinitions.Hotspot("Workshop", "Workbench", "Workbench", 15440);

        Assert.AreEqual(available, service.FindFurnitureChoices(character, hotspot, bench, MakeFlatpack).Contains(product));
        Assert.AreEqual(available, service.FindFurnitureChoice(character, hotspot, bench, MakeFlatpack, product.Key) is not null);
    }

    private static (ConstructionSkillService Service, ICharacter Character, ComposedTestContainer Inventory,
        ICharacterStatistics Statistics, ConstructionFurnitureDefinition Recipe, TestItemBuilder Builder) CreateMaterialBuild(int flatpackItemId = 0)
    {
        var (inventory, character, builder, _) = SkillTaskTestSupport.CreateScenario();
        var statistics = Substitute.For<ICharacterStatistics>();
        character.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(1);
        var moneyPouch = new Hagalaz.Services.GameWorld.Model.Creatures.Characters.MoneyPouchContainer(character, builder);
        character.MoneyPouch.Returns(moneyPouch);
        var recipe = ConstructionTestDefinitions.Furniture("CrudeChair", 1001, 2001, 1, [new(960, 2)], [1539], 2,
            2347, 8794, 66, "Chair", FlatpackItemId: flatpackItemId);
        var service = new ConstructionSkillService(builder, NullLogger<ConstructionSkillService>.Instance,
            Substitute.For<IConstructionCatalog>());
        return (service, character, inventory, statistics, recipe, builder);
    }

    private static void Give(ComposedTestContainer inventory, TestItemBuilder builder, int itemId, int count)
    {
        for (var index = 0; index < count; index++)
            Assert.IsTrue(inventory.AddItem(builder.Create().WithId(itemId).Build()));
    }
}
