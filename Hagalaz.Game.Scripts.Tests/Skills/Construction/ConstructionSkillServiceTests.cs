using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Items;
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
        var basicChair = new ConstructionFurnitureDefinition("BasicChair", 1001, 2001, 1, [new(1, 1)], [], 0, 1, 1, 10,
            "Chair", FlatpackItemId: 3001);
        var oakChair = new ConstructionFurnitureDefinition("OakChair", 1002, 2002, 5, [new(1, 1)], [], 0, 1, 1, 20,
            "Chair", PredecessorKey: "BasicChair");
        var workbench = new ConstructionFurnitureDefinition("Workbench", 1003, 2003, 1, [new(1, 1)], [], 0, 1, 1, 10,
            "Workbench", FlatpackLevelLimit: 5);
        var mahoganyChair = new ConstructionFurnitureDefinition("MahoganyChair", 1004, 2004, 5, [new(1, 1)], [], 0, 1, 1, 30,
            "Chair", FlatpackItemId: 3003);
        catalog.Furniture.Returns([basicChair, oakChair, workbench, mahoganyChair]);

        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        character.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(1);
        var service = new ConstructionSkillService(Substitute.For<IItemBuilder>(), NullLogger<ConstructionSkillService>.Instance, catalog);
        var chairHotspot = new ConstructionHotspotDefinition("Parlour", "Chair", "Chair", 1);
        var workbenchHotspot = new ConstructionHotspotDefinition("Workshop", "Workbench", "Workbench", 2);

        CollectionAssert.AreEqual(new[] { basicChair.Key }, service.FindFurnitureChoices(character, chairHotspot, null, BuildFurniture).Select(recipe => recipe.Key).ToArray());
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
        catalog.Rooms.Returns([new ConstructionRoomDefinition("Kitchen", "Kitchen", 5, 100, 1, 1)]);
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
        var recipe = new ConstructionFurnitureDefinition("OakChair", 1002, 2002, 5, [new(1, 1)], [], 0, 1, 1, 20, "Chair");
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

    private static (ConstructionSkillService Service, ICharacter Character, ComposedTestContainer Inventory,
        ICharacterStatistics Statistics, ConstructionFurnitureDefinition Recipe, TestItemBuilder Builder) CreateMaterialBuild(int flatpackItemId = 0)
    {
        var byIdentity = new Dictionary<(int Id, int Count), IItem>();
        var builder = new TestItemBuilder((id, count) =>
        {
            if (!byIdentity.TryGetValue((id, count), out var item))
            {
                item = ComposedTestContainer.CreateTestItem(id, count);
                item.ItemDefinition.Stackable.Returns(true);
                byIdentity[(id, count)] = item;
            }
            return item;
        });
        var inventory = new ComposedTestContainer(12);
        var character = Substitute.For<ICharacter>();
        character.Inventory.Returns(inventory);
        var moneyPouch = new Hagalaz.Services.GameWorld.Model.Creatures.Characters.MoneyPouchContainer(character, builder);
        character.MoneyPouch.Returns(moneyPouch);
        var statistics = Substitute.For<ICharacterStatistics>();
        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(1);
        character.Statistics.Returns(statistics);
        var recipe = new ConstructionFurnitureDefinition("CrudeChair", 1001, 2001, 1, [new(960, 2)], [1539], 2,
            2347, 8794, 66, "Chair", FlatpackItemId: flatpackItemId);
        var service = new ConstructionSkillService(builder, NullLogger<ConstructionSkillService>.Instance,
            Substitute.For<IConstructionCatalog>());
        return (service, character, inventory, statistics, recipe, builder);
    }

    private static void Give(ComposedTestContainer inventory, TestItemBuilder builder, int itemId, int count) =>
        Assert.IsTrue(inventory.AddItem(builder.Create().WithId(itemId).WithCount(count).Build()));
}
