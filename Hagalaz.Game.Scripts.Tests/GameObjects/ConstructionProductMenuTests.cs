using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Builders.Widget;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Dialogues.Generic;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Model.Widgets;
using Hagalaz.Game.Scripts.Skills.Construction;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Tests.GameObjects;

[TestClass]
public sealed class ConstructionProductMenuTests
{
    [TestMethod]
    public async Task HouseScriptFactoryBindsCatalogMarkersAndPlacedPieces()
    {
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.HouseContent.Returns(ConstructionHouseContent.Revision742);
        catalog.Hotspots.Returns([
            ConstructionTestDefinitions.Hotspot("Parlour", "Rug", "Rug", 20001, 20002, 20003),
            ConstructionTestDefinitions.Hotspot("Bedroom", "Rug", "Rug", 20001, 20002, 20003),
            ConstructionTestDefinitions.Hotspot("Parlour", "Fireplace", "Fireplace", 20004),
            ConstructionTestDefinitions.Hotspot("Kitchen", "Stove", "KitchenStove", 20005),
            ConstructionTestDefinitions.Hotspot("DiningRoom", "Bench", "DiningBench", 20006)
        ]);
        catalog.Furniture.Returns([
            ConstructionTestDefinitions.Furniture("BrownRug", 13590, 8316, 2, [new(8790, 2)], [], 0, 2347, 8794,
                30, "Rug", CompanionObjectId: 13589, Content: new ConstructionFurnitureContent([], RugCornerObjectId: 13588)),
            ConstructionTestDefinitions.Furniture("Fireplace", 13609, 8325, 3, [new(1761, 3)], [], 0, 2347, 8794,
                30, "Fireplace", Content: new ConstructionFurnitureContent([], LitObjectId: 13610)),
            ConstructionTestDefinitions.Furniture("Stove", 13560, 8237, 5, [new(960, 5)], [], 0, 2347, 8794, 30, "KitchenStove"),
            ConstructionTestDefinitions.Furniture("KitchenTable", 13561, 8238, 5, [new(960, 5)], [], 0, 2347, 8794, 30, "KitchenTable"),
            ConstructionTestDefinitions.Furniture("KitchenShelf", 13562, 8239, 5, [new(960, 5)], [], 0, 2347, 8794, 30, "KitchenShelf",
                Content: new ConstructionFurnitureContent([7688])),
            ConstructionTestDefinitions.Furniture("Bench", 13300, 8108, 5, [new(960, 5)], [], 0, 2347, 8794, 30, "DiningBench")
        ]);

        var registrations = new List<(int ObjectId, Type ScriptType)>();
        await foreach (var script in new HouseFurnitureScriptFactory(catalog).GetScripts())
            registrations.Add(script);

        CollectionAssert.AreEquivalent(new[] { 20001, 20002, 20003, 20004, 20005, 20006, 13588, 13589, 13590, 13609, 13610, 13560, 13561, 13562, 13300, 15478, 13405, 15313, 15314 },
            registrations.Select(script => script.ObjectId).ToArray());
        Assert.AreEqual(typeof(HouseObject), registrations.Single(script => script.ObjectId == 20001).ScriptType);
        Assert.AreEqual(typeof(HouseObject), registrations.Single(script => script.ObjectId == 15478).ScriptType);
        Assert.AreEqual(typeof(HouseObject), registrations.Single(script => script.ObjectId == 13405).ScriptType);
        Assert.AreEqual(typeof(HouseObject), registrations.Single(script => script.ObjectId == 15313).ScriptType);
        Assert.AreEqual(typeof(HouseObject), registrations.Single(script => script.ObjectId == 15314).ScriptType);
        Assert.AreEqual(typeof(HouseFireplaceObject), registrations.Single(script => script.ObjectId == 13609).ScriptType);
        Assert.AreEqual(typeof(HouseFireplaceObject), registrations.Single(script => script.ObjectId == 13610).ScriptType);
        Assert.AreEqual(typeof(HouseKitchenObject), registrations.Single(script => script.ObjectId == 13560).ScriptType);
        Assert.AreEqual(typeof(HouseObject), registrations.Single(script => script.ObjectId == 13561).ScriptType);
        Assert.AreEqual(typeof(HouseKitchenObject), registrations.Single(script => script.ObjectId == 13562).ScriptType);
        Assert.AreEqual(typeof(HouseDiningBenchObject), registrations.Single(script => script.ObjectId == 13300).ScriptType);
    }

    [TestMethod]
    public void WorkbenchPaginatesCategoriesAndOpensTheSelectedProducts()
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var (dialogue, accessor, widget) = SetUpDialogue(owner, target);
        var itemService = Substitute.For<IItemService>();
        var products = new InteractiveDialogueScript(accessor, itemService, Substitute.For<IWidgetOptionBuilder>());
        owner.ServiceProvider.GetService(typeof(InteractiveDialogueScript)).Returns(products);
        owner.Widgets.GetOpenWidget((int)DialogueInterfaces.InteractiveChatBox).Returns(widget);
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.Furniture.Returns([
            .. Recipes("Chair", 8309, 7), .. Recipes("KitchenTable", 8246, 3), .. Recipes("KitchenBarrel", 8239, 6),
            .. Recipes("DiningTable", 8115, 7), .. Recipes("DiningBench", 8108, 7)
        ]);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        houses.CanPerformAction(owner, target, MakeFlatpack).Returns(true);
        var choices = catalog.Furniture;
        houses.FindFurnitureChoices(owner, target, MakeFlatpack).Returns(choices);
        var builder = Substitute.For<IItemBuilder>();
        var kitchen = new KitchenSupplies(builder, itemService, catalog);
        var script = new HouseObject(new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, catalog, Substitute.For<IConstructionSkillService>(), kitchen)));
        script.Initialize(target);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option5Click);
        houses.DidNotReceive().FindFurnitureChoices(owner, target, MakeFlatpack);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        houses.Received(1).FindFurnitureChoices(owner, target, MakeFlatpack);
        owner.Widgets.Received(1).OpenDialogue(dialogue, false, target);
        dialogue.PerformDialogueOptionClick("Next page");
        dialogue.PerformDialogueOptionClick("Dining benches");

        CollectionAssert.AreEqual(Enumerable.Range(8108, 7).ToArray(), products.ProductIds);
        products.PerformMakeProductCallback(8121, 1);
        products.PerformMakeProductCallback(8114, 1);
        houses.DidNotReceive().QueueFurnitureChoice(owner, target, MakeFlatpack, new ConstructionFurnitureKey("DiningBench8121"));
        houses.Received(1).QueueFurnitureChoice(owner, target, MakeFlatpack, new ConstructionFurnitureKey("DiningBench8114"));
    }

    [TestMethod]
    public void LeaveMenuOffersExitAndRoomRemovalFromTheConstructionMenu()
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var (dialogue, _, _) = SetUpDialogue(owner, target);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        houses.CanPerformAction(owner, target, Leave).Returns(true);
        houses.FindRoomOptions(owner, target, RemoveRoom).Returns([new HouseRoomOption("Parlour", 1, 0, 0, 1)]);
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var menu = new HouseConstructionMenu(houses, catalog, Substitute.For<IConstructionSkillService>(), kitchen);
        var interaction = new HouseConstructionInteraction(houses, menu);

        Assert.IsTrue(interaction.TryHandleClick(owner, target, GameObjectClickType.Option1Click));
        dialogue.PerformDialogueOptionClick("Leave your house");

        houses.Received(1).QueueAction(owner, target, Leave);
    }

    [TestMethod]
    public void SuppliesWrapToFirstPageAndRecheckInstalledFurnitureBeforePagingOrTaking()
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var (dialogue, _, _) = SetUpDialogue(owner, target);
        var itemService = Substitute.For<IItemService>();
        itemService.FindItemDefinitionById(7738).Name.Returns("Tea leaves");
        itemService.FindItemDefinitionById(1927).Name.Returns("Bucket of milk");
        itemService.FindItemDefinitionById(1944).Name.Returns("Egg");
        itemService.FindItemDefinitionById(1933).Name.Returns("Pot of flour");
        var catalog = Substitute.For<IConstructionCatalog>();
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var larder = ConstructionTestDefinitions.Furniture("OakLarder", 13566, 8234, 33, [], [], 0, 2347, 8794, 480, "KitchenLarder",
            Content: new ConstructionFurnitureContent([7738, 1927, 1944, 1933]));
        houses.FindInstalledFurniture(owner, target).Returns(larder);
        var builder = Substitute.For<IItemBuilder>();
        var kitchen = new KitchenSupplies(builder, itemService, catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, catalog, Substitute.For<IConstructionSkillService>(), kitchen));
        var script = new HouseKitchenObject(interaction, new WaterContainerFiller(builder), kitchen,
            new HouseTea(houses, builder, NullLogger<HouseTea>.Instance, catalog));
        script.Initialize(target);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        dialogue.PerformDialogueOptionClick("Next page");
        dialogue.PerformDialogueOptionClick("First page");
        dialogue.PerformDialogueOptionClick("Next page");
        owner.Widgets.Received(4).OpenDialogue(dialogue, false, target);

        dialogue.PerformDialogueOptionClick("Take Pot of flour");
        builder.Received(1).Create();

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        dialogue.PerformDialogueOptionClick("Next page");
        houses.FindInstalledFurniture(owner, target).Returns(_ => null);
        dialogue.PerformDialogueOptionClick("Take Pot of flour");
        builder.Received(1).Create();

        houses.FindInstalledFurniture(owner, target).Returns(larder);
        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        houses.FindInstalledFurniture(owner, target).Returns(_ => null);
        dialogue.PerformDialogueOptionClick("Next page");
        owner.Widgets.Received(7).OpenDialogue(dialogue, false, target);
    }

    private static (DefaultDialogueScript Dialogue, ICharacterContextAccessor Accessor, IWidget Widget) SetUpDialogue(ICharacter owner, IGameObject target)
    {
        var widgets = Substitute.For<IWidgetContainer>();
        owner.Widgets.Returns(widgets);
        var provider = Substitute.For<IServiceProvider>();
        owner.ServiceProvider.Returns(provider);
        var context = Substitute.For<ICharacterContext>();
        context.Character.Returns(owner);
        var accessor = Substitute.For<ICharacterContextAccessor>();
        accessor.Context.Returns(context);
        var dialogue = new DefaultDialogueScript(accessor);
        var widget = Substitute.For<IWidget>();
        dialogue.Initialize(widget);
        widgets.OpenDialogue(dialogue, false, target).Returns(true);
        provider.GetService(typeof(DefaultDialogueScript)).Returns(dialogue);
        return (dialogue, accessor, widget);
    }

    private static IEnumerable<ConstructionFurnitureDefinition> Recipes(string group, int first, int count) =>
        Enumerable.Range(first, count).Select(id => ConstructionTestDefinitions.Furniture($"{group}{id}", id, id,
            1, [new(960, 1)], [], 0, 2347, 8794, 30, group,
            Content: new ConstructionFurnitureContent([])));
}
