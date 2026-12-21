using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Scripts.Skills.Construction;
using Hagalaz.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.GameObjects;

[TestClass]
public sealed class HouseTeaTests
{
    [TestMethod]
    public async Task ItemScriptFactoryRegistersCatalogKitchenItems()
    {
        var catalog = ConstructionTestData.CreateCatalog();
        var registrations = new List<(int ItemId, Type ScriptType)>();
        await foreach (var registration in new HouseKitchenItemScriptFactory(catalog).GetScripts())
            registrations.Add(registration);

        CollectionAssert.AreEqual(HouseKitchenItemScriptFactory.ItemScriptIds(catalog.KitchenContent).ToArray(), registrations.Select(registration => registration.ItemId).ToArray());
        Assert.IsTrue(registrations.All(registration => registration.ScriptType == typeof(HouseKitchenItem)));
        foreach (var ordinaryItemId in new[] { 1923, 1925, 1927, 1933, 1944, 1957, 1985 })
            Assert.IsFalse(registrations.Any(registration => registration.ItemId == ordinaryItemId));
    }

    [TestMethod]
    public void GameplayValidatorRejectsCollisionsAcrossKitchenItemStates()
    {
        var kitchen = ConstructionTestData.KitchenContent;
        var collision = kitchen.Drinks[0] with { ItemId = kitchen.Tea.KettleItemId };
        var invalid = kitchen with { Drinks = kitchen.Drinks.SetItem(0, collision) };

        Assert.ThrowsExactly<InvalidOperationException>(() => ValidateGameplayContent(invalid));
    }

    [TestMethod]
    public void GameplayValidatorAcceptsValidBaseline()
    {
        IConstructionGameplayContentValidator validator = new ConstructionGameplayContentValidator();
        validator.Validate(ConstructionTestDefinitions.HouseContent, ConstructionTestData.KitchenContent,
            [ConstructionTestDefinitions.Room("Garden", "Garden", 1, 1000, 232, 635)], [StarterChair()]);
    }

    [TestMethod]
    public void GameplayValidatorRejectsMissingKitchenArraysBeforeEnumeratingIdentities()
    {
        var kitchen = ConstructionTestData.KitchenContent with { Drinks = default };

        Assert.ThrowsExactly<InvalidOperationException>(() => ValidateGameplayContent(kitchen));
    }

    [TestMethod]
    public void GameplayValidatorRejectsDefaultTeaItemArraysBeforeEnumeratingIdentities()
    {
        var kitchen = ConstructionTestData.KitchenContent;
        var invalidPot = kitchen.Tea.Teapots[0] with { TeaItemIds = default };
        var invalid = kitchen with
        {
            Tea = kitchen.Tea with { Teapots = kitchen.Tea.Teapots.SetItem(0, invalidPot) }
        };

        Assert.ThrowsExactly<InvalidOperationException>(() => ValidateGameplayContent(invalid));
    }

    [TestMethod]
    public void GameplayValidatorRejectsMissingFireplaceLitObject()
    {
        var fireplace = ConstructionTestDefinitions.Furniture("Fireplace", 13609, 8325, 3, [], [], 0, 2347, 8794, 30,
            "Fireplace", Content: new ConstructionFurnitureContent([]));

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ValidateGameplayContent(ConstructionTestData.KitchenContent, StarterChair(), fireplace));
    }

    [TestMethod]
    public void GameplayValidatorRejectsDuplicateFurnitureProductIds()
    {
        var chair = StarterChair();
        var duplicate = chair with { Key = new ConstructionFurnitureKey("OtherChair") };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ValidateGameplayContent(ConstructionTestData.KitchenContent, chair, duplicate));
    }

    [TestMethod]
    [DataRow("ChapelWindow", 2002)]
    [DataRow("DiningBench", 2001)]
    public void GameplayValidatorRejectsSharedFurnitureObjectWithDifferentPreviewOrScript(string group, int previewItemId)
    {
        var chair = StarterChair();
        var other = chair with
        {
            Key = new ConstructionFurnitureKey("OtherFurniture"),
            HotspotGroup = new ConstructionFurnitureGroup(group),
            PreviewItemId = previewItemId
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ValidateGameplayContent(ConstructionTestData.KitchenContent, chair, other));
    }

    [TestMethod]
    public void GameplayValidatorRejectsMissingFurniturePredecessor()
    {
        var chair = StarterChair() with
        {
            Key = new ConstructionFurnitureKey("OakChair"),
            PreviewItemId = 2002,
            RequiredLevel = 5,
            PredecessorKey = new ConstructionFurnitureKey("MissingChair")
        };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ValidateGameplayContent(ConstructionTestData.KitchenContent, StarterChair(), chair));
    }

    [TestMethod]
    public void HeatingRequiresAnInstalledStoveAndRechecksItWhenTheTimerFinishes()
    {
        var fixture = new Fixture();
        var kettle = ComposedTestContainer.CreateTestItem(7690);
        fixture.Inventory.SetItem(0, kettle);
        var stove = Substitute.For<IGameObject>();
        ITaskItem? queued = null;
        fixture.Character.When(character => character.QueueTask(Arg.Any<ITaskItem>()))
            .Do(call => queued = call.Arg<ITaskItem>());

        fixture.Houses.FindInstalledFurniture(fixture.Character, stove).Returns(Stove(supportsKettle: false));
        Assert.IsFalse(fixture.Tea.TryBoil(fixture.Character, stove, kettle));
        Assert.IsNull(queued);

        fixture.Houses.FindInstalledFurniture(fixture.Character, stove).Returns(Stove(supportsKettle: true));
        Assert.IsTrue(fixture.Tea.TryBoil(fixture.Character, stove, kettle));
        Assert.IsNotNull(queued);
        var interrupted = queued;
        interrupted.Tick();
        Assert.AreSame(kettle, fixture.Inventory.Items[0]);
        fixture.Houses.FindInstalledFurniture(fixture.Character, stove).Returns(static _ => null);
        interrupted.Tick();
        interrupted.Tick();
        Assert.AreSame(kettle, fixture.Inventory.Items[0]);

        fixture.Houses.FindInstalledFurniture(fixture.Character, stove).Returns(Stove(supportsKettle: true));
        Assert.IsTrue(fixture.Tea.TryBoil(fixture.Character, stove, kettle));
        Assert.IsNotNull(queued);
        queued.Tick();
        queued.Tick();
        queued.Tick();
        Assert.AreEqual(7691, fixture.Inventory.Items[0]?.Id);
    }

    [TestMethod]
    public void BrewingConsumesLeavesAndMakesFourServingsEvenWithAFullInventory()
    {
        var fixture = new Fixture();
        var leaves = ComposedTestContainer.CreateTestItem(7738);
        var emptyPot = ComposedTestContainer.CreateTestItem(7726);
        var hotKettle = ComposedTestContainer.CreateTestItem(7691);
        var milk = ComposedTestContainer.CreateTestItem(1927);
        fixture.Inventory.SetItem(0, leaves);
        fixture.Inventory.SetItem(1, emptyPot);
        fixture.Inventory.SetItem(2, hotKettle);
        fixture.Inventory.SetItem(3, milk);
        Assert.IsTrue(fixture.Script.UseItemOnItem(emptyPot, leaves, fixture.Character));
        Assert.IsNull(fixture.Inventory.Items[0]);
        var prepared = fixture.Inventory.Items[1]!;
        Assert.AreEqual(7724, prepared.Id);

        fixture.Inventory.SetItem(0, ComposedTestContainer.CreateTestItem(7735));
        Assert.AreEqual(0, fixture.Inventory.Items.FreeSlots);
        fixture.Statistics.GetSkillLevel(StatisticsConstants.Cooking).Returns(19);
        Assert.IsTrue(fixture.Script.UseItemOnItem(hotKettle, prepared, fixture.Character));
        Assert.AreSame(prepared, fixture.Inventory.Items[1]);
        Assert.AreSame(hotKettle, fixture.Inventory.Items[2]);
        fixture.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Cooking, 52);

        fixture.Statistics.GetSkillLevel(StatisticsConstants.Cooking).Returns(20);
        Assert.IsTrue(fixture.Script.UseItemOnItem(hotKettle, prepared, fixture.Character));
        Assert.IsFalse(fixture.Script.UseItemOnItem(hotKettle, prepared, fixture.Character));
        fixture.Statistics.Received(1).AddExperience(StatisticsConstants.Cooking, 52);
        Assert.AreEqual(7688, fixture.Inventory.Items[2]?.Id);

        foreach (var next in new[] { 7718, 7720, 7722, 7726 })
        {
            fixture.Inventory.SetItem(0, ComposedTestContainer.CreateTestItem(7735));
            Assert.IsTrue(fixture.Script.UseItemOnItem(fixture.Inventory.Items[0]!, fixture.Inventory.Items[1]!, fixture.Character));
            Assert.AreEqual(7736, fixture.Inventory.Items[0]?.Id);
            Assert.AreEqual(next, fixture.Inventory.Items[1]?.Id);
        }

        Assert.IsTrue(fixture.Script.UseItemOnItem(milk, fixture.Inventory.Items[0]!, fixture.Character));
        Assert.AreEqual(7737, fixture.Inventory.Items[0]?.Id);
        Assert.AreEqual(1925, fixture.Inventory.Items[3]?.Id);
        fixture.Statistics.Received(1).AddExperience(StatisticsConstants.Cooking, 52);
    }

    [TestMethod]
    [DataRow(7730, 7728, 1)]
    [DataRow(7734, 7732, 2)]
    [DataRow(7737, 7735, 3)]
    public void DrinkingReturnsTheCupAndCapsTheConstructionBoost(int teaId, int cupId, int boost)
    {
        var fixture = new Fixture();
        var drink = ComposedTestContainer.CreateTestItem(teaId);
        fixture.Inventory.SetItem(0, drink);
        fixture.Statistics.LevelForExperience(StatisticsConstants.Construction).Returns(30);
        fixture.Character.EventManager.SendEvent(Arg.Any<EatAllowEvent>()).Returns(true);
        fixture.Houses.IsInHouse(fixture.Character).Returns(false);
        fixture.Script.ItemClickedInInventory(ComponentClickType.LeftClick, drink, fixture.Character);
        Assert.AreSame(drink, fixture.Inventory.Items[0]);

        fixture.Houses.IsInHouse(fixture.Character).Returns(true);
        fixture.Script.ItemClickedInInventory(ComponentClickType.LeftClick, drink, fixture.Character);
        Assert.AreEqual(cupId, fixture.Inventory.Items[0]?.Id);
        fixture.Statistics.Received(1).HealSkill(StatisticsConstants.Construction, 30 + boost, boost);
    }

    [TestMethod]
    public void TemporaryLevelsDoNotIncreaseThePlotOrRoomLimits()
    {
        var fixture = new Fixture();
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.Rooms.Returns([ConstructionTestDefinitions.Room("Garden", "Garden", 1, 0, 0, 0)]);
        catalog.Progression.Returns(new ConstructionProgression(1000, 3, 20, [new(15, 4), new(30, 5), new(45, 6), new(60, 7)],
            [new(1, 20), new(38, 21), new(44, 22), new(50, 23), new(56, 24), new(62, 25), new(68, 26),
                new(74, 27), new(80, 28), new(86, 29), new(92, 30), new(96, 31), new(99, 32)]));
        var construction = new ConstructionSkillService(fixture.Items, NullLogger<ConstructionSkillService>.Instance, catalog);
        fixture.Statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(16);
        fixture.Statistics.LevelForExperience(StatisticsConstants.Construction).Returns(14);
        Assert.AreEqual(0, construction.FindAvailableRooms(fixture.Character, 1, 2, 2).Count);
        Assert.AreEqual(1, construction.FindAvailableRooms(fixture.Character, 2, 2, 2).Count);

        fixture.Statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(39);
        fixture.Statistics.LevelForExperience(StatisticsConstants.Construction).Returns(37);
        Assert.AreEqual(0, construction.FindAvailableRooms(fixture.Character, 2, 2, 20).Count);
        Assert.AreEqual(1, construction.FindAvailableRooms(fixture.Character, 2, 2, 19).Count);
    }

    [TestMethod]
    [DataRow(7731, 7728, ComponentClickType.Option2Click)]
    [DataRow(7692, 7702, ComponentClickType.Option3Click)]
    public void EmptyingTeaReturnsTheContainerWithoutABoost(int originalId, int emptyId, ComponentClickType click)
    {
        var fixture = new Fixture();
        var original = ComposedTestContainer.CreateTestItem(originalId);
        fixture.Inventory.SetItem(0, original);

        fixture.Script.ItemClickedInInventory(click, original, fixture.Character);

        Assert.AreEqual(emptyId, fixture.Inventory.Items[0]?.Id);
        fixture.Statistics.DidNotReceive().HealSkill(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>());
    }

    private static ConstructionFurnitureDefinition Stove(bool supportsKettle) =>
        ConstructionTestDefinitions.Furniture("Stove", 13533, 8219, 24, [new(2353, 4)], [], 0, 2347, 8794, 80, "KitchenStove",
            Content: new ConstructionFurnitureContent([], SupportsKettle: supportsKettle));

    private static void ValidateGameplayContent(ConstructionKitchenContent kitchen, params ConstructionFurnitureDefinition[] furniture)
    {
        IConstructionGameplayContentValidator validator = new ConstructionGameplayContentValidator();
        var furnitureDefinitions = furniture.Length == 0 ? ImmutableArray.Create(StarterChair()) : furniture.ToImmutableArray();
        validator.Validate(ConstructionTestDefinitions.HouseContent, kitchen,
            [ConstructionTestDefinitions.Room("Garden", "Garden", 1, 1000, 232, 635)], furnitureDefinitions);
    }

    private static ConstructionFurnitureDefinition StarterChair() =>
        ConstructionTestDefinitions.Furniture("CrudeWoodenChair", 1001, 2001, 1, [new(1, 1)], [], 0, 1, 1, 10);

    private sealed class Fixture
    {
        public ICharacter Character { get; } = Substitute.For<ICharacter>();
        public ICharacterStatistics Statistics { get; } = Substitute.For<ICharacterStatistics>();
        public IPlayerOwnedHouseService Houses { get; } = Substitute.For<IPlayerOwnedHouseService>();
        public ComposedTestContainer Inventory { get; } = new(4);
        public TestItemBuilder Items { get; } = new(ComposedTestContainer.CreateTestItem);
        public IConstructionCatalog Catalog { get; } = ConstructionTestData.CreateCatalog();
        public HouseTea Tea { get; }
        public HouseKitchenItem Script { get; }

        public Fixture()
        {
            Character.Inventory.Returns(Inventory);
            Character.Statistics.Returns(Statistics);
            Houses.IsInHouse(Character).Returns(true);
            Tea = new HouseTea(Houses, Items, NullLogger<HouseTea>.Instance, Catalog);
            Script = new HouseKitchenItem(Houses, Items, Tea, Catalog);
        }
    }
}
