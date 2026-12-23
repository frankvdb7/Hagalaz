using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Builders.Widget;
using Hagalaz.Game.Abstractions.Data;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Scripts.Dialogues.Generic;
using Hagalaz.Game.Scripts.Equipment.Barrows;
using Hagalaz.Game.Scripts.Items.Tabs;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Model.Widgets;
using Hagalaz.Game.Scripts.Skills.Construction;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Model.Items;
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
        catalog.HouseContent.Returns(ConstructionTestDefinitions.HouseContent);
        catalog.Hotspots.Returns([
            ConstructionTestDefinitions.Hotspot("Parlour", "Rug", "Rug", 20001, 20002, 20003),
            ConstructionTestDefinitions.Hotspot("Bedroom", "Rug", "Rug", 20001, 20002, 20003),
            ConstructionTestDefinitions.Hotspot("Parlour", "Fireplace", "Fireplace", 20004),
            ConstructionTestDefinitions.Hotspot("Kitchen", "Stove", "KitchenStove", 20005),
            ConstructionTestDefinitions.Hotspot("DiningRoom", "Bench", "DiningBench", 20006)
        ]);
        catalog.Furniture.Returns([
            ConstructionTestDefinitions.Furniture("BrownRug", 13590, 8316, 2, [new(8790, 2)], [], 0, 2347, 8794,
                30, "Rug", CompanionObjectId: 13589, Content: new ConstructionFurnitureContent([], CornerObjectId: 13588)),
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

        CollectionAssert.AreEquivalent(new[] { 20001, 20002, 20003, 20004, 20005, 20006, 13588, 13589, 13590, 13609, 13610, 13560, 13561, 13562, 13300, 15478, 13405, 15307, 15308, 15313, 15314, 15317, 13197 },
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
        Assert.AreEqual(typeof(HouseSeatObject), registrations.Single(script => script.ObjectId == 13300).ScriptType);
        Assert.AreEqual(typeof(HouseChapelAltarObject), registrations.Single(script => script.ObjectId == 13197).ScriptType);
    }

    [TestMethod]
    [DataRow(42000, true, 4708, 0)]
    [DataRow(41999, true, 4860, 41999)]
    [DataRow(42000, false, 4860, 42000)]
    public void ArmourStandRepairsBrokenBarrowsEquipmentOnlyWithFundsAndCurrentStand(int coins, bool standStillInstalled,
        int expectedItemId, int expectedCoins)
    {
        var owner = Substitute.For<ICharacter>();
        var target = Substitute.For<IGameObject>();
        var (dialogue, _, _) = SetUpDialogue(owner, target);
        var inventory = new ComposedTestContainer(1);
        var brokenHood = ComposedTestContainer.CreateTestItem(4860);
        inventory.SetItem(0, brokenHood);
        owner.Inventory.Returns(inventory);
        owner.EventManager.Returns(Substitute.For<IEventManager>());
        owner.Statistics.Returns(Substitute.For<ICharacterStatistics>());
        owner.Statistics.LevelForExperience(StatisticsConstants.Smithing).Returns(60);
        var coinDefinition = Substitute.For<IItemDefinition>();
        coinDefinition.Stackable.Returns(true);
        var coinScript = Substitute.For<IItemScript>();
        coinScript.CanStackItem(Arg.Any<IItem>(), Arg.Any<IItem>(), Arg.Any<bool>()).Returns(true);
        var equipmentDefinition = Substitute.For<IEquipmentDefinition>();
        var defaultEquipment = Substitute.For<IEquipmentScript>();
        var items = new TestItemBuilder((id, count) => id == 995
            ? new Item(id, count, coinDefinition, equipmentDefinition, coinScript, defaultEquipment)
            : ComposedTestContainer.CreateTestItem(id, count));
        var pouch = new MoneyPouchContainer(owner, items);
        owner.MoneyPouch.Returns(pouch);
        Assert.IsTrue(pouch.Add(coins));
        var equipment = Substitute.For<IEquipmentScriptProvider>();
        equipment.FindEquipmentScriptById(4859).Returns(new AhrimEquipment());
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        houses.FindInstalledFurniture(owner, target).Returns(ConstructionTestDefinitions.Furniture(
            "ArmourStand", 13715, 8391, 55, [new(8778, 8), new(3420, 1)], [], 0, 2347, 8794, 500, "WorkshopRepair",
            Content: new ConstructionFurnitureContent([], RepairTier: 3)));
        var catalog = ConstructionTestData.CreateCatalog();
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(),
            new KitchenSupplies(items, Substitute.For<IItemService>(), catalog));
        var script = new HouseWorkshopRepairObject(new HouseConstructionInteraction(houses, menu, catalog), items, equipment);
        script.Initialize(target);

        Assert.IsTrue(script.UseItemOnGameObject(brokenHood, owner));
        if (!standStillInstalled)
            houses.FindInstalledFurniture(owner, target).Returns(_ => null);
        var confirm = $"Repair for {42000:N0} coins";
        dialogue.PerformDialogueOptionClick(confirm);
        dialogue.PerformDialogueOptionClick(confirm);

        Assert.AreEqual(expectedItemId, inventory.Items[0]?.Id);
        Assert.AreEqual(expectedCoins, pouch.Count);
    }

    [TestMethod]
    [DataRow("StudyCrystalBall", 1381, 0, "Fire", 1387, 0)]
    [DataRow("StudyCrystalBall", 1397, 110, null, 1397, 110)]
    [DataRow("StudyElementalSphere", 1397, 110, "Fire (100 runes)", 1393, 10)]
    [DataRow("StudyElementalSphere", 1397, 99, "Fire (100 runes)", 1397, 99)]
    [DataRow("StudyElementalSphere", 1405, 1100, null, 1405, 1100)]
    [DataRow("StudyCrystalOfPower", 1405, 1100, "Fire (1000 runes)", 1401, 100)]
    [DataRow("StudyCrystalOfPower", 1405, 1100, "Fire (1000 runes)", 1405, 1100, false)]
    public void StudyCrystal_ChangesOnlyEligibleStavesForTheExactRuneCost(string crystalKey, int staffId,
        int fireRunes, string? choice, int expectedStaff, int expectedRunes, bool stillInstalled = true)
    {
        var owner = Substitute.For<ICharacter>();
        var target = Substitute.For<IGameObject>();
        var (dialogue, _, _) = SetUpDialogue(owner, target);
        var inventory = new ComposedTestContainer(2);
        var runeDefinition = Substitute.For<IItemDefinition>();
        runeDefinition.Stackable.Returns(true);
        var staffDefinition = Substitute.For<IItemDefinition>();
        var equipmentDefinition = Substitute.For<IEquipmentDefinition>();
        var itemScript = Substitute.For<IItemScript>();
        var equipmentScript = Substitute.For<IEquipmentScript>();
        var items = new TestItemBuilder((id, count) => new Item(id, count, id == 554 ? runeDefinition : staffDefinition,
            equipmentDefinition, itemScript, equipmentScript));
        var staff = items.Create().WithId(staffId).WithCount(1).Build();
        inventory.SetItem(0, staff);
        if (fireRunes > 0)
            inventory.SetItem(1, items.Create().WithId(554).WithCount(fireRunes).Build());
        owner.Inventory.Returns(inventory);

        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = ConstructionTestData.CreateCatalog();
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(),
            new KitchenSupplies(items, Substitute.For<IItemService>(), catalog));
        var script = new HouseStudyCrystalObject(new HouseConstructionInteraction(houses, menu, catalog), items);
        script.Initialize(target);
        var maxRuneCost = crystalKey switch { "StudyElementalSphere" => 100, "StudyCrystalOfPower" => 1000, _ => 0 };
        houses.FindInstalledFurniture(owner, target).Returns(ConstructionTestDefinitions.Furniture(
            crystalKey, 13659, 8351, 42, [new(567, 1)], [], 0, 2347, 8794, 280, "StudyCrystal",
            Content: new ConstructionFurnitureContent([], MaxStaffRuneCost: maxRuneCost)));

        Assert.IsTrue(script.UseItemOnGameObject(staff, owner));
        if (choice is null)
        {
            owner.Widgets.DidNotReceive().OpenDialogue(dialogue, false, target);
        }
        else
        {
            if (!stillInstalled)
                houses.FindInstalledFurniture(owner, target).Returns(_ => null);
            dialogue.PerformDialogueOptionClick(choice);
            dialogue.PerformDialogueOptionClick(choice);
        }

        Assert.AreEqual(expectedStaff, inventory.Items[0]?.Id);
        Assert.AreEqual(expectedRunes, inventory.Items.GetCountById(554));
    }

    [TestMethod]
    public void PortalChamber_OffersDirectionAndUsesTheConfiguredSpellLanding()
    {
        var owner = Substitute.For<ICharacter>();
        var focus = Substitute.For<IGameObject>();
        var frame = Substitute.For<IGameObject>();
        var (dialogue, _, _) = SetUpDialogue(owner, focus);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var features = Substitute.For<IHouseFeatureService>();
        var teleports = Substitute.For<ITeleportSpellCatalog>();
        var arrival = new TeleportSpellDto { ButtonId = 40, SpellBook = MagicBook.StandardBook, CoordX = 3213, CoordY = 3428 };
        teleports.Teleports.Returns([arrival]);
        var catalog = ConstructionTestData.CreateCatalog();
        var menu = new HouseConstructionMenu(houses, features, catalog, Substitute.For<IConstructionSkillService>(),
            new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog));
        var interaction = new HouseConstructionInteraction(houses, menu, catalog);
        var focusScript = new HousePortalChamberObject(interaction, features, teleports);
        focusScript.Initialize(focus);
        houses.FindInstalledFurniture(owner, focus).Returns(ConstructionTestDefinitions.Furniture(
            "TeleportFocus", 13640, 8331, 50, [new(3420, 2)], [], 0, 2347, 8794, 40, "PortalFocus"));
        features.FindPortalFrames(owner, focus).Returns([new("PortalWest", frame)]);
        focusScript.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        dialogue.PerformDialogueOptionClick("Portal 1");
        dialogue.PerformDialogueOptionClick("Varrock");
        features.Received(1).QueuePortalDirection(owner, focus, frame, "Varrock");

        var frameScript = new HousePortalChamberObject(interaction, features, teleports);
        frameScript.Initialize(frame);
        houses.FindInstalledFurniture(owner, frame).Returns(ConstructionTestDefinitions.Furniture(
            "TeakPortal", 13636, 8328, 50, [new(8780, 3)], [], 0, 2347, 8794, 270, "PortalFrame"));
        features.FindPortalArrival(owner, frame).Returns(arrival);
        owner.Area.Script.CanDoStandardTeleport(owner).Returns(true);
        owner.EventManager.SendEvent(Arg.Any<TeleportAllowEvent>()).Returns(true);
        owner.ServiceProvider.GetService(typeof(IMapRegionService)).Returns(Substitute.For<IMapRegionService>());
        var tasks = new List<ITaskItem>();
        owner.When(character => character.QueueTask(Arg.Any<ITaskItem>())).Do(call => tasks.Add(call.Arg<ITaskItem>()!));

        frameScript.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        for (var tick = 0; tick < 5; tick++)
            foreach (var task in tasks)
                task.Tick();

        owner.Movement.Received(1).Teleport(Arg.Is<ITeleport>(teleport =>
            teleport != null && teleport.Location.X == 3213 && teleport.Location.Y == 3428 && teleport.Location.Dimension == 0));
    }

    [TestMethod]
    [DataRow("DemonLectern")]
    [DataRow("TeakDemonLectern")]
    [DataRow("MahoganyDemonLectern")]
    public void DemonLectern_BananaTabletPaysOnceAndBreaksOnlyWithBones(string key)
    {
        var owner = Substitute.For<ICharacter>();
        var target = Substitute.For<IGameObject>();
        var (_, accessor, widget) = SetUpDialogue(owner, target);
        var inventory = new ComposedTestContainer(4);
        owner.Inventory.Returns(inventory);
        var stack = Substitute.For<IItemDefinition>();
        stack.Stackable.Returns(true);
        var single = Substitute.For<IItemDefinition>();
        var items = new TestItemBuilder((id, count) => new Item(id, count, id is 555 or 557 or 561 or 8014 ? stack : single,
            Substitute.For<IEquipmentDefinition>(), Substitute.For<IItemScript>(), Substitute.For<IEquipmentScript>()));
        inventory.SetItem(0, items.Create().WithId(1761).WithCount(1).Build());
        inventory.SetItem(1, items.Create().WithId(557).WithCount(2).Build());
        inventory.SetItem(2, items.Create().WithId(555).WithCount(2).Build());
        inventory.SetItem(3, items.Create().WithId(561).WithCount(1).Build());
        var service = Substitute.For<IItemService>();
        owner.Magic.Returns(new Magic(owner, service));
        owner.Statistics.GetSkillLevel(StatisticsConstants.Magic).Returns(15);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = ConstructionTestData.CreateCatalog();
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(),
            new KitchenSupplies(items, service, catalog));
        var spells = Substitute.For<IMagicMiscSpellCatalog>();
        spells.GetDefinition(MagicMiscSpellId.BonesToBananas).Returns(new MagicMiscSpellDto
        {
            RequiredLevel = 15, BaseExperience = 25, RequiredRunes = [RuneType.Earth, RuneType.Water, RuneType.Nature],
            RequiredRuneCounts = [2, 2, 1]
        });
        var script = new HouseStudyLecternObject(new HouseConstructionInteraction(houses, menu, catalog), items,
            Substitute.For<ITeleportSpellCatalog>(), spells);
        script.Initialize(target);
        var demonTier = key switch { "MahoganyDemonLectern" => 3, "TeakDemonLectern" => 2, _ => 1 };
        houses.FindInstalledFurniture(owner, target).Returns(ConstructionTestDefinitions.Furniture(
            key, 13644, 8336, 47, [new(8778, 2)], [], 0, 2347, 8794, 120, "StudyLectern",
            Content: new ConstructionFurnitureContent([], LecternDemonTier: demonTier)));
        var products = new InteractiveDialogueScript(accessor, service, Substitute.For<IWidgetOptionBuilder>());
        owner.ServiceProvider.GetService(typeof(InteractiveDialogueScript)).Returns(products);
        owner.Widgets.GetOpenWidget((int)DialogueInterfaces.InteractiveChatBox).Returns(widget);
        ITaskItem? task = null;
        owner.When(c => c.QueueTask(Arg.Any<ITaskItem>())).Do(call => task = call.Arg<ITaskItem>());
        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        CollectionAssert.Contains(products.ProductIds, 8014);
        products.PerformMakeProductCallback(8014, 1);
        for (var tick = 0; tick < 7; tick++)
            task!.Tick();
        var tablet = new BonesConversionTablet(items);
        var result = inventory.Items.Single(item => item != null)!;
        Assert.AreEqual(8014, result.Id);
        tablet.ItemClickedInInventory(ComponentClickType.LeftClick, result, owner);
        Assert.AreEqual(1, inventory.Items.GetCountById(8014));
        inventory.AddItem(items.Create().WithId(526).WithCount(1).Build());
        inventory.AddItem(items.Create().WithId(532).WithCount(1).Build());
        tablet.ItemClickedInInventory(ComponentClickType.LeftClick, result, owner);
        Assert.AreEqual(0, inventory.Items.GetCountById(8014));
        Assert.AreEqual(2, inventory.Items.GetCountById(1963));
        owner.Statistics.Received(1).AddExperience(StatisticsConstants.Magic, Arg.Any<double>());
        owner.Statistics.Received().AddExperience(StatisticsConstants.Magic, 25);
    }

    [TestMethod]
    [DataRow(8016, 29, 1637, 2550)]
    [DataRow(8017, 41, 1639, 2552)]
    [DataRow(8018, 53, 1698, 1725)]
    [DataRow(8019, 61, 1700, 1731)]
    [DataRow(8020, 76, 1702, 1712)]
    [DataRow(8021, 88, 6581, 6585)]
    public async Task EnchantJewelleryTablet_EnchantsMatchingJewelleryFromDatabaseOnUseAndBreak(
        int tabletId, int buttonId, int sourceId, int productId)
    {
        var owner = Substitute.For<ICharacter>();
        var inventory = new ComposedTestContainer(4);
        owner.Inventory.Returns(inventory);
        var queued = new List<Func<CancellationToken, Task>>();
        owner.When(c => c.QueueTask(Arg.Any<Func<CancellationToken, Task>>()))
            .Do(call => queued.Add(call.Arg<Func<CancellationToken, Task>>()!));
        var stack = Substitute.For<IItemDefinition>();
        stack.Stackable.Returns(true);
        var single = Substitute.For<IItemDefinition>();
        var items = new TestItemBuilder((id, count) => new Item(id, count, id is >= 8016 and <= 8021 ? stack : single,
            Substitute.For<IEquipmentDefinition>(), Substitute.For<IItemScript>(), Substitute.For<IEquipmentScript>()));
        var magicService = Substitute.For<IMagicService>();
        var product = new EnchantingSpellProductDto { ButtonId = buttonId, ResourceId = sourceId, ProductId = productId };
        magicService.FindEnchantingSpellProductByButtonId(buttonId, sourceId)
            .Returns(Task.FromResult<EnchantingSpellProductDto?>(product));
        magicService.FindEnchantingSpellProductsByButtonId(buttonId)
            .Returns(Task.FromResult<IReadOnlyList<EnchantingSpellProductDto>>([product]));
        var scopeFactory = Substitute.For<Microsoft.Extensions.DependencyInjection.IServiceScopeFactory>();
        scopeFactory.CreateScope().Returns(_ =>
        {
            var scope = Substitute.For<Microsoft.Extensions.DependencyInjection.IServiceScope>();
            var provider = Substitute.For<IServiceProvider>();
            provider.GetService(typeof(IMagicService)).Returns(magicService);
            scope.ServiceProvider.Returns(provider);
            return scope;
        });
        var tablet = items.Create().WithId(tabletId).WithCount(2).Build();
        var wrongItem = items.Create().WithId(526).WithCount(1).Build();
        inventory.SetItem(0, tablet);
        inventory.SetItem(1, wrongItem);
        var script = new EnchantJewelleryTablet(items, scopeFactory);

        Assert.IsTrue(script.UseItemOnItem(tablet, wrongItem, owner));
        await RunQueuedAsync();
        Assert.AreEqual(2, inventory.Items.GetCountById(tabletId));
        script.ItemClickedInInventory(ComponentClickType.LeftClick, tablet, owner);
        await RunQueuedAsync();
        Assert.AreEqual(2, inventory.Items.GetCountById(tabletId));

        var first = items.Create().WithId(sourceId).WithCount(1).Build();
        var second = items.Create().WithId(sourceId).WithCount(1).Build();
        inventory.SetItem(2, first);
        inventory.SetItem(3, second);

        Assert.IsTrue(script.UseItemOnItem(first, tablet, owner));
        await RunQueuedAsync();
        Assert.AreEqual(productId, inventory.Items[2]?.Id);
        Assert.AreEqual(1, inventory.Items.GetCountById(tabletId));

        script.ItemClickedInInventory(ComponentClickType.LeftClick, inventory.Items[0]!, owner);
        await RunQueuedAsync();
        Assert.AreEqual(productId, inventory.Items[3]?.Id);
        Assert.AreEqual(0, inventory.Items.GetCountById(tabletId));
        owner.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Magic, Arg.Any<double>());

        async Task RunQueuedAsync()
        {
            while (queued.Count > 0)
            {
                var next = queued[0];
                queued.RemoveAt(0);
                await next(CancellationToken.None);
            }
        }
    }

    [TestMethod]
    public void CostumeStorage_RejectsItemsWithExtraDataClearly()
    {
        var owner = Substitute.For<ICharacter>();
        var inventory = new ComposedTestContainer(2);
        owner.Inventory.Returns(inventory);
        var itemDefinition = Substitute.For<IItemDefinition>();
        var equipmentDefinition = Substitute.For<IEquipmentDefinition>();
        equipmentDefinition.Slot.Returns(Hagalaz.Game.Abstractions.Collections.EquipmentSlot.Hat);
        var items = new TestItemBuilder((id, count) => new Item(id, count, itemDefinition, equipmentDefinition,
            Substitute.For<IItemScript>(), Substitute.For<IEquipmentScript>()));
        var repaired = Substitute.For<IItem>();
        repaired.Id.Returns(4708);
        repaired.Count.Returns(1);
        repaired.ExtraData.Returns([-1L]);
        repaired.ItemDefinition.Returns(itemDefinition);
        repaired.EquipmentDefinition.Returns(equipmentDefinition);
        inventory.SetItem(0, repaired);
        var service = new ConstructionSkillService(items, NullLogger<ConstructionSkillService>.Instance, ConstructionTestData.CreateCatalog());

        Assert.IsFalse(service.TryStoreCostumeItem(owner, ConstructionFurnitureGroup.ArmourCase, 4708));
        Assert.AreEqual(4708, inventory.Items[0]?.Id);
        owner.Received(1).SendChatMessage("You cannot store items with charges or special state here.");
    }

    [TestMethod]
    [DataRow("TeakEagleLectern", "finish", 10, 2)]
    [DataRow("TeakEagleLectern", "remove", 10, 1)]
    [DataRow("TeakEagleLectern", "interrupt", 10, 1)]
    [DataRow("TeakEagleLectern", "finish", 9, 1)]
    [DataRow("EagleLectern", "finish", 10, 0)]
    public void StudyLectern_CamelotBatchChecksTierAndMaterialsPerTablet(string key, string action, int air, int made)
    {
        var owner = Substitute.For<ICharacter>();
        var target = Substitute.For<IGameObject>();
        var (_, accessor, widget) = SetUpDialogue(owner, target);
        var inventory = new ComposedTestContainer(4);
        var definition = Substitute.For<IItemDefinition>();
        definition.Stackable.Returns(true);
        var clay = Substitute.For<IItemDefinition>();
        var items = new TestItemBuilder((id, count) => new Item(id, count, id == 1761 ? clay : definition,
            Substitute.For<IEquipmentDefinition>(), Substitute.For<IItemScript>(), Substitute.For<IEquipmentScript>()));
        inventory.SetItem(0, items.Create().WithId(1761).WithCount(1).Build());
        inventory.SetItem(1, items.Create().WithId(556).WithCount(air).Build());
        inventory.SetItem(2, items.Create().WithId(563).WithCount(2).Build());
        inventory.SetItem(3, items.Create().WithId(1761).WithCount(1).Build());
        owner.Inventory.Returns(inventory);
        var service = Substitute.For<IItemService>();
        service.FindItemDefinitionById(556).Name.Returns("Air rune");
        owner.Magic.Returns(new Magic(owner, service));
        owner.Statistics.GetSkillLevel(StatisticsConstants.Magic).Returns(45);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = ConstructionTestData.CreateCatalog();
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(),
            new KitchenSupplies(items, service, catalog));
        var teleports = Substitute.For<ITeleportSpellCatalog>();
        teleports.Teleports.Returns([
            new TeleportSpellDto { ButtonId = 40, SpellBook = MagicBook.StandardBook },
            new TeleportSpellDto { ButtonId = 51, SpellBook = MagicBook.StandardBook, RequiredLevel = 45,
                RequiredRunes = [RuneType.Air, RuneType.Law], RequiredRuneCounts = [5, 1], Experience = 55.5 }
        ]);
        var script = new HouseStudyLecternObject(new HouseConstructionInteraction(houses, menu, catalog), items, teleports,
            Substitute.For<IMagicMiscSpellCatalog>());
        script.Initialize(target);
        var eagleTier = key is "TeakEagleLectern" or "MahoganyEagleLectern" ? 2 : 1;
        houses.FindInstalledFurniture(owner, target).Returns(ConstructionTestDefinitions.Furniture(
            key, 13645, 8337, 57, [new(8780, 2)], [], 0, 2347, 8794, 180, "StudyLectern",
            Content: new ConstructionFurnitureContent([], LecternEagleTier: eagleTier)));
        var products = new InteractiveDialogueScript(accessor, service, Substitute.For<IWidgetOptionBuilder>());
        owner.ServiceProvider.GetService(typeof(InteractiveDialogueScript)).Returns(products);
        owner.Widgets.GetOpenWidget((int)DialogueInterfaces.InteractiveChatBox).Returns(widget);
        var tasks = new List<ITaskItem>();
        owner.When(c => c.QueueTask(Arg.Any<ITaskItem>())).Do(call => tasks.Add(call.Arg<ITaskItem>()!));
        EventHappened<CreatureInterruptedEvent>? interrupt = null;
        owner.RegisterEventHandler(Arg.Do<EventHappened<CreatureInterruptedEvent>>(handler => interrupt = handler));
        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        OnComponentClick? increase = null;
        OnComponentClick? select = null;
        widget.ParentId.Returns((int)DialogueInterfaces.InteractiveChatBox);
        widget.When(w => w.AttachClickHandler(15, Arg.Any<OnComponentClick>()))
            .Do(call => select = call.ArgAt<OnComponentClick>(1));
        widget.When(w => w.AttachClickHandler(24, Arg.Any<OnComponentClick>()))
            .Do(call => increase = call.ArgAt<OnComponentClick>(1));
        products.Initialize(widget);
        products.OnOpen();
        increase!(24, ComponentClickType.LeftClick, 0, 0);
        if (key == "EagleLectern")
        {
            products.PerformMakeProductCallback(8010, 2);
            CollectionAssert.DoesNotContain(products.ProductIds, 8010);
            Assert.IsEmpty(tasks);
            return;
        }

        select!(15, ComponentClickType.SpecialClick, 0, 0);
        select(15, ComponentClickType.SpecialClick, 0, 0);
        var task = tasks.Single();
        for (var tick = 0; tick < 6; tick++)
            task.Tick();
        Assert.AreEqual(0, inventory.Items.GetCountById(8010));
        task.Tick();
        Assert.AreEqual(1, inventory.Items.GetCountById(8010));
        if (action == "remove")
            houses.FindInstalledFurniture(owner, target).Returns(_ => null);
        if (action == "interrupt")
            interrupt!(new CreatureInterruptedEvent(owner, target));
        for (var tick = 0; tick < 8; tick++)
            task.Tick();

        Assert.AreEqual(made, inventory.Items.GetCountById(8010));
        Assert.AreEqual(2 - made, inventory.Items.GetCountById(1761));
        Assert.AreEqual(2 - made, inventory.Items.GetCountById(563));
        Assert.AreEqual(air - made * 5, inventory.Items.GetCountById(556));
        owner.Statistics.Received(made).AddExperience(StatisticsConstants.Magic, 55.5);
    }

    [TestMethod]
    [DataRow("ShoeBox", "Shoe colour", ColorType.FeetColor, true)]
    [DataRow("TeakDrawers", "Top colour", ColorType.TorsoColor, false)]
    [DataRow("TeakWardrobe", "Top colour", ColorType.TorsoColor, true)]
    [DataRow("MahoganyWardrobe", "Leg colour", ColorType.LegColor, false)]
    [DataRow("GildedWardrobe", "Leg colour", ColorType.LegColor, true)]
    [DataRow("FancyTeakDresser", "Hair colour", ColorType.HairColor, false)]
    [DataRow("MahoganyDresser", "Hair colour", ColorType.HairColor, true)]
    public void Bedroom_ChangesOnlyTheSelectedColourWhileInstalled(string key, string choice, ColorType part, bool allowed)
    {
        var (owner, houses, target, dialogue, colours, next) = OpenBedroomMenu(key, part == ColorType.HairColor ? "Dresser" : "Wardrobe");
        owner.Appearance.GetColor(part).Returns(200);
        dialogue.PerformDialogueOptionClick(choice);
        owner.Appearance.DidNotReceive().SetColor(Arg.Any<ColorType>(), Arg.Any<int>());
        colours.PerformDialogueOptionClick("Next colour");
        houses.FindInstalledFurniture(owner, target).Returns(_ => null);
        next.PerformDialogueOptionClick("Previous colour");
        owner.Appearance.Received(allowed ? 1 : 0).SetColor(Arg.Any<ColorType>(), Arg.Any<int>());
        if (allowed)
            owner.Appearance.Received().SetColor(part, part switch { ColorType.FeetColor => 55, ColorType.HairColor => 20, _ => 32 });
        owner.Appearance.DidNotReceive().SetLook(Arg.Any<LookType>(), Arg.Any<int>());
    }

    [TestMethod]
    [DataRow("ShavingStand", false, "Shave", LookType.BeardLook, 14)]
    [DataRow("OakShavingStand", false, "Beard style", LookType.BeardLook, 12)]
    [DataRow("OakShavingStand", true, "Hair style", LookType.HairLook, 50)]
    [DataRow("OakDresser", false, "Hair style", LookType.HairLook, -1)]
    [DataRow("TeakDresser", false, "Hair style", LookType.HairLook, 3)]
    [DataRow("FancyTeakDresser", false, "Hair style", LookType.HairLook, 8)]
    [DataRow("GildedDresser", true, "Hair style", LookType.HairLook, 54)]
    [DataRow("GildedDresser", true, "Beard style", LookType.BeardLook, -1)]
    public void Preen_UsesOnlyTheAvailableStyles(string key, bool female, string choice, LookType part, int expected)
    {
        var (owner, _, _, dialogue, styles, _) = OpenBedroomMenu(key, "Dresser", female);
        owner.Appearance.GetLook(part).Returns(female ? 45 : part == LookType.BeardLook ? 14 : 0);
        dialogue.PerformDialogueOptionClick(choice);
        styles.PerformDialogueOptionClick("Previous style");
        AssertLookChanged(owner, part, expected);
    }

    [TestMethod]
    [DataRow("ShoeBox", false, "Hand style", LookType.WristLook, -1)]
    [DataRow("OakDrawers", false, "Hand style", LookType.WristLook, 33)]
    [DataRow("OakDrawers", true, "Sleeve style", LookType.ArmsLook, -1)]
    [DataRow("OakWardrobe", true, "Sleeve style", LookType.ArmsLook, 61)]
    [DataRow("TeakDrawers", false, "Sleeve style", LookType.ArmsLook, 26)]
    [DataRow("TeakDrawers", true, "Top style", LookType.TorsoLook, -1)]
    [DataRow("TeakWardrobe", true, "Top style", LookType.TorsoLook, 56)]
    [DataRow("TeakWardrobe", false, "Leg style", LookType.LegsLook, -1)]
    [DataRow("MahoganyWardrobe", false, "Leg style", LookType.LegsLook, 36)]
    [DataRow("GildedWardrobe", true, "Leg style", LookType.LegsLook, 70)]
    public void Wardrobe_ChangesOnlyAnUnlockedClothingStyle(string key, bool female, string choice, LookType part, int expected)
    {
        var (owner, _, _, menu, styles, cycle) = OpenBedroomMenu(key, "Wardrobe", female);
        menu.PerformDialogueOptionClick("Clothing styles");
        styles.PerformDialogueOptionClick(choice);
        owner.Appearance.DidNotReceive().SetLook(Arg.Any<LookType>(), Arg.Any<int>());
        cycle.PerformDialogueOptionClick("Next style");
        AssertLookChanged(owner, part, expected);
    }

    private static void AssertLookChanged(ICharacter owner, LookType part, int expected)
    {
        owner.Appearance.DidNotReceive().SetColor(Arg.Any<ColorType>(), Arg.Any<int>());
        owner.Appearance.Received(expected < 0 ? 0 : 1).SetLook(Arg.Any<LookType>(), Arg.Any<int>());
        if (expected < 0)
            return;
        owner.Appearance.Received().SetLook(part, expected);
        owner.Appearance.Received(1).DrawCharacter();
        owner.Appearance.Received(1).Refresh();
    }

    private static (ICharacter Owner, IPlayerOwnedHouseService Houses, IGameObject Target, DefaultDialogueScript Menu,
        DefaultDialogueScript Options, DefaultDialogueScript Next) OpenBedroomMenu(string key, string group, bool female = false)
    {
        var owner = Substitute.For<ICharacter>();
        var target = Substitute.For<IGameObject>();
        var (dialogue, accessor, widget) = SetUpDialogue(owner, target);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = ConstructionTestData.CreateCatalog();
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(),
            new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog));
        var script = new HouseBedroomAppearanceObject(new HouseConstructionInteraction(houses, menu, catalog));
        script.Initialize(target);
        var appearanceOptions = key switch
        {
            "ShoeBox" => new ConstructionAppearanceOptions(ShoeColours: 8),
            "OakDrawers" => new ConstructionAppearanceOptions(ShoeColours: 8, HasHands: true),
            "OakWardrobe" or "TeakDrawers" => new ConstructionAppearanceOptions(ShoeColours: 8, HasHands: true, HasSleeves: true),
            "TeakWardrobe" => new ConstructionAppearanceOptions(ShoeColours: 8, TopColours: 8, HasHands: true, HasSleeves: true, HasTops: true),
            "MahoganyWardrobe" => new ConstructionAppearanceOptions(ShoeColours: 8, TopColours: 8, HasHands: true, HasSleeves: true, HasTops: true, HasLegs: true),
            "GildedWardrobe" => new ConstructionAppearanceOptions(ShoeColours: 8, TopColours: 8, LegColours: 8, HasHands: true, HasSleeves: true, HasTops: true, HasLegs: true),
            "ShavingStand" => new ConstructionAppearanceOptions(Beards: 1),
            "OakShavingStand" => new ConstructionAppearanceOptions(Beards: 4, FemaleHair: 6),
            "OakDresser" => new ConstructionAppearanceOptions(Beards: 8, FemaleHair: 7),
            "TeakDresser" => new ConstructionAppearanceOptions(Beards: 8, MaleHair: 4, FemaleHair: 9),
            "FancyTeakDresser" => new ConstructionAppearanceOptions(Beards: 8, MaleHair: 9, FemaleHair: 9),
            "MahoganyDresser" => new ConstructionAppearanceOptions(Beards: 8, MaleHair: 9, FemaleHair: 9, HairColours: 7, FemaleHairColours: 7),
            "GildedDresser" => new ConstructionAppearanceOptions(Beards: 8, MaleHair: 9, FemaleHair: 10, HairColours: 12, FemaleHairColours: 13),
            _ => new ConstructionAppearanceOptions()
        };
        houses.FindInstalledFurniture(owner, target).Returns(ConstructionTestDefinitions.Furniture(
            key, 13155, 8038, 20, [new(960, 2)], [], 0, 2347, 8794, 58, group,
            Content: new ConstructionFurnitureContent([], AppearanceOptions: appearanceOptions)));
        var options = new DefaultDialogueScript(accessor);
        options.Initialize(widget);
        var next = new DefaultDialogueScript(accessor);
        next.Initialize(widget);
        owner.ServiceProvider.GetService(typeof(DefaultDialogueScript)).Returns(_ => dialogue, _ => options, _ => next, _ =>
        {
            var repeated = new DefaultDialogueScript(accessor);
            repeated.Initialize(widget);
            return repeated;
        });
        owner.Widgets.OpenDialogue(Arg.Any<DefaultDialogueScript>(), false, target).Returns(true);
        owner.Appearance.Female.Returns(female);
        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        return (owner, houses, target, dialogue, options, next);
    }

    [TestMethod]
    public void ObserveTelescope_ReportsOnlyTheCurrentView()
    {
        var owner = Substitute.For<ICharacter>();
        var target = Substitute.For<IGameObject>();
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var features = Substitute.For<IHouseFeatureService>();
        var catalog = ConstructionTestData.CreateCatalog();
        var menu = new HouseConstructionMenu(houses, features, catalog, Substitute.For<IConstructionSkillService>(),
            new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog));
        var script = new HouseStudyTelescopeObject(new HouseConstructionInteraction(houses, menu, catalog), features);
        script.Initialize(target);
        features.IsTelescopeBlocked(owner, target).Returns(true, false, (bool?)null);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("What's this? A close up of a wall!");
        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("You look through the telescope, but you can't see any shooting stars.");
        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("Nothing interesting happens.");
    }

    [TestMethod]
    public void StudyChart_DescribesTheInstalledChart()
    {
        var owner = Substitute.For<ICharacter>();
        var target = Substitute.For<IGameObject>();
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = ConstructionTestData.CreateCatalog();
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(),
            new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog));
        var script = new HouseStudyChartObject(new HouseConstructionInteraction(houses, menu, catalog));
        script.Initialize(target);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("Nothing interesting happens.");

        houses.FindInstalledFurniture(owner, target).Returns(ConstructionTestDefinitions.Furniture(
            "StudyAstronomicalChart", 13663, 8355, 63, [new(8790, 3)], [], 0, 2347, 8794, 45, "StudyChart",
            Content: new ConstructionFurnitureContent([], InteractionMessage: "You trace the positions of stars on the chart.")));
        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("You trace the positions of stars on the chart.");
    }

    [TestMethod]
    [DataRow("Dining benches", "DiningBench", 8108, 1)]
    [DataRow("Wardrobes", "Wardrobe", 8038, 1)]
    [DataRow("Dressers", "Dresser", 8045, 2)]
    public void WorkbenchPaginatesCategoriesAndOpensTheSelectedProducts(string category, string group, int first, int pages)
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var (dialogue, accessor, widget, itemService, products) = SetUpProductDialogue(owner, target);
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.Furniture.Returns([
            .. Recipes("Chair", 8309, 7), .. Recipes("KitchenTable", 8246, 3), .. Recipes("KitchenBarrel", 8239, 6),
            .. Recipes("DiningTable", 8115, 7), .. Recipes("DiningBench", 8108, 7),
            .. Recipes("Wardrobe", 8038, 7), .. Recipes("Dresser", 8045, 7)
        ]);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        houses.CanPerformAction(owner, target, MakeFlatpack).Returns(true);
        var choices = catalog.Furniture;
        houses.FindFurnitureChoices(owner, target, MakeFlatpack).Returns(choices);
        var builder = Substitute.For<IItemBuilder>();
        var kitchen = new KitchenSupplies(builder, itemService, catalog);
        var script = new HouseObject(new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog));
        script.Initialize(target);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option5Click);
        houses.DidNotReceive().FindFurnitureChoices(owner, target, MakeFlatpack);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        houses.Received(1).FindFurnitureChoices(owner, target, MakeFlatpack);
        owner.Widgets.Received(1).OpenDialogue(dialogue, false, target);
        for (var page = 0; page < pages; page++)
        {
            var next = new DefaultDialogueScript(accessor);
            next.Initialize(widget);
            owner.ServiceProvider.GetService(typeof(DefaultDialogueScript)).Returns(next);
            owner.Widgets.OpenDialogue(next, false, target).Returns(true);
            dialogue.PerformDialogueOptionClick("Next page");
            dialogue = next;
        }
        dialogue.PerformDialogueOptionClick(category);

        CollectionAssert.AreEqual(Enumerable.Range(first, 7).ToArray(), products.ProductIds);
        products.PerformMakeProductCallback(8121, 1);
        products.PerformMakeProductCallback(first + 6, 1);
        houses.DidNotReceive().QueueFurnitureChoice(owner, target, MakeFlatpack, new ConstructionFurnitureKey("DiningTable8121"));
        houses.Received(1).QueueFurnitureChoice(owner, target, MakeFlatpack, new ConstructionFurnitureKey($"{group}{first + 6}"));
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
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen);
        var interaction = new HouseConstructionInteraction(houses, menu, catalog);

        Assert.IsTrue(interaction.TryHandleClick(owner, target, GameObjectClickType.Option1Click));
        dialogue.PerformDialogueOptionClick("Leave your house");

        houses.Received(1).QueueAction(owner, target, Leave);
    }

    [TestMethod]
    [DataRow(HouseStairDirection.Up, GameObjectClickType.Option2Click, GameObjectClickType.Option3Click)]
    [DataRow(HouseStairDirection.Down, GameObjectClickType.Option3Click, GameObjectClickType.Option2Click)]
    public void SpiralStaircase_OnlyQueuesTheReachableDirection(HouseStairDirection direction, GameObjectClickType valid, GameObjectClickType invalid)
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen);
        var interaction = new HouseConstructionInteraction(houses, menu, catalog);

        houses.CanPerformAction(owner, target, ClimbStairs, direction).Returns(true);
        var spiral = new ConstructionFurnitureDefinition(new("SpiralStaircase"), 13503, 8258, 67, [], [], 0, 2347, 8794,
            1040, ConstructionFurnitureGroup.HallStairsOrRug, new([], DownstairsObjectId: 13503));
        houses.FindInstalledFurniture(owner, target).Returns(spiral);

        Assert.IsTrue(interaction.TryHandleClick(owner, target, invalid));
        houses.DidNotReceiveWithAnyArgs().QueueAction(owner, target, ClimbStairs);
        Assert.IsTrue(interaction.TryHandleClick(owner, target, valid));
        houses.Received(1).QueueAction(owner, target, ClimbStairs, direction);
    }

    [TestMethod]
    [DataRow(13675, GameObjectClickType.Option1Click, 13678)]
    [DataRow(13678, GameObjectClickType.Option2Click, 13675)]
    public void Trapdoor_OpenAndCloseReplaceTheSameObject(int currentId, GameObjectClickType click, int nextId)
    {
        var target = Substitute.For<IGameObject>();
        target.Id.Returns(currentId);
        var owner = Substitute.For<ICharacter>();
        var objects = Substitute.For<IGameObjectService>();
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IGameObjectService)).Returns(objects);
        owner.ServiceProvider.Returns(services);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen);
        var interaction = new HouseConstructionInteraction(houses, menu, catalog);

        houses.FindInstalledFurniture(owner, target).Returns(new ConstructionFurnitureDefinition(new("OakTrapdoor"), 13675, 8367, 68,
            [], [], 0, 2347, 8794, 300, new("ThroneTrapdoor"), new([], OpenTrapdoorObjectId: 13678, OublietteLadderObjectId: 13328)));

        Assert.IsTrue(interaction.TryHandleClick(owner, target, click));
        objects.Received(1).UpdateGameObject(Arg.Is<GameObjectUpdate>(update =>
            update != null && update.Instance == target && update.Id == nextId && update.Rotation == target.Rotation));
        houses.DidNotReceive().QueueAction(owner, target, ClimbStairs);
    }

    [TestMethod]
    public void StraightStaircase_QueuesTheRecipeAfterChoosingItsDirection()
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var (dialogue, accessor, widget, itemService, products) = SetUpProductDialogue(owner, target);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), itemService, catalog);
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen);
        var staircase = new ConstructionFurnitureDefinition(new("OakStaircase"), 13497, 8249, 27, [], [], 0, 2347, 8794,
            680, ConstructionFurnitureGroup.HallStairsOrRug, new([], DownstairsObjectId: 13498));

        menu.OfferFurniture(owner, target, BuildFurniture, [staircase]);
        products.PerformMakeProductCallback(8249, 1);
        houses.DidNotReceiveWithAnyArgs().QueueFurnitureChoice(owner, target, BuildFurniture, staircase.Key);
        dialogue.PerformDialogueOptionClick("Build stairs down");
        houses.Received(1).QueueFurnitureChoice(owner, target, BuildFurniture, staircase.Key, descends: true);
    }

    [TestMethod]
    public void CancellingFlatpackCategoriesDiscardsTheOldSelection()
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var (dialogue, _, _) = SetUpDialogue(owner, target);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen);

        menu.OfferFurniture(owner, target, MakeFlatpack, Recipes("Chair", 8309, 11).ToArray());
        dialogue.PerformDialogueOptionClick("Cancel");
        dialogue.PerformDialogueOptionClick("Parlour chairs (1/2)");

        owner.Widgets.Received(1).CloseChatboxOverlay();
        houses.DidNotReceive().FindFurnitureChoices(owner, target, MakeFlatpack);
        houses.DidNotReceiveWithAnyArgs().QueueFurnitureChoice(default!, default!, default, default);
    }

    [TestMethod]
    public void FlatpackProductMenuAcceptsOneSingleItemSelection()
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var (_, accessor, widget) = SetUpDialogue(owner, target);
        var items = Substitute.For<IItemService>();
        var products = new InteractiveDialogueScript(accessor, items, Substitute.For<IWidgetOptionBuilder>());
        owner.ServiceProvider.GetService(typeof(InteractiveDialogueScript)).Returns(products);
        owner.Widgets.GetOpenWidget((int)DialogueInterfaces.InteractiveChatBox).Returns(widget);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), items, catalog);
        var menu = new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen);
        var recipe = Recipes("Chair", 8309, 1).Single();

        menu.OfferFurniture(owner, target, MakeFlatpack, [recipe]);
        products.PerformMakeProductCallback(recipe.PreviewItemId, 0);
        products.PerformMakeProductCallback(recipe.PreviewItemId, 2);
        products.PerformMakeProductCallback(9999, 1);
        houses.DidNotReceiveWithAnyArgs().QueueFurnitureChoice(default!, default!, default, default);
        products.PerformMakeProductCallback(recipe.PreviewItemId, 1);
        products.PerformMakeProductCallback(recipe.PreviewItemId, 1);

        houses.Received(1).QueueFurnitureChoice(owner, target, MakeFlatpack, recipe.Key);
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
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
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

    [TestMethod]
    public void CostumeStorage_OpensClosesAndOffersWithdrawals()
    {
        var target = Substitute.For<IGameObject>();
        var currentId = 18772;
        target.Id.Returns(_ => currentId);
        target.Rotation.Returns(1);
        var owner = Substitute.For<ICharacter>();
        var (dialogue, _, _) = SetUpDialogue(owner, target);
        var objectService = Substitute.For<IGameObjectService>();
        objectService.When(service => service.UpdateGameObject(Arg.Any<GameObjectUpdate>()))
            .Do(call => currentId = call.Arg<GameObjectUpdate>()!.Id);
        owner.ServiceProvider.GetService(typeof(IGameObjectService)).Returns(objectService);
        var itemService = Substitute.For<IItemService>();
        itemService.FindItemDefinitionById(1052).Name.Returns("Cape of legends");
        var catalog = Substitute.For<IConstructionCatalog>();
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var features = Substitute.For<IHouseFeatureService>();
        var box = ConstructionTestDefinitions.Furniture("OakFancyDressBox", 18772, 9823, 44, [], [], 0, 2347, 8794, 120,
            "FancyDressBox", Content: new ConstructionFurnitureContent([], OpenObjectId: 18773, StorageCapacity: 2));
        houses.FindInstalledFurniture(owner, target).Returns(box);
        features.FindStoredCostumeItems(owner, target).Returns([1052]);
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), itemService, catalog);
        var menu = new HouseConstructionMenu(houses, features, catalog, Substitute.For<IConstructionSkillService>(), kitchen);
        var interaction = new HouseConstructionInteraction(houses, menu, catalog);
        var script = new HouseCostumeStorageObject(interaction, features, menu);
        script.Initialize(target);

        var cape = Substitute.For<IItem>();
        cape.Id.Returns(1052);
        Assert.IsTrue(script.UseItemOnGameObject(cape, owner));
        features.DidNotReceiveWithAnyArgs().QueueStoreCostumeItem(default!, default!, default);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        Assert.AreEqual(18773, currentId);

        Assert.IsTrue(script.UseItemOnGameObject(cape, owner));
        features.Received(1).QueueStoreCostumeItem(owner, target, 1052);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        dialogue.PerformDialogueOptionClick("Withdraw Cape of legends");
        features.Received(1).QueueWithdrawCostumeItem(owner, target, 1052);

        itemService.FindItemDefinitionById(1053).Name.Returns("Cape of legends");
        features.FindStoredCostumeItems(owner, target).Returns([1052, 1053]);
        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        dialogue.PerformDialogueOptionClick("Withdraw Cape of legends (#1053)");
        features.Received(1).QueueWithdrawCostumeItem(owner, target, 1053);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option2Click);
        Assert.AreEqual(18772, currentId);
    }

    [TestMethod]
    public void MountedGlory_OffersStandardTeleportDestinations()
    {
        var target = Substitute.For<IGameObject>();
        target.Id.Returns(13523);
        var owner = Substitute.For<ICharacter>();
        var (dialogue, _, _) = SetUpDialogue(owner, target);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var glory = ConstructionTestDefinitions.Furniture("MountedAmuletOfGlory", 13523, 8283, 47,
            [], [], 0, 2347, 8794, 270, "QuestGuildTrophy",
            Content: new ConstructionFurnitureContent([], TeleportDestinations:
            [
                new("Edgeville", 3087, 3496),
                new("Karamja", 2918, 3176),
                new("Draynor Village", 3105, 3251),
                new("Al Kharid", 3293, 3163)
            ]));
        houses.FindInstalledFurniture(owner, target).Returns(glory);
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
        var script = new HouseMountedGloryObject(interaction);
        script.Initialize(target);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);

        owner.Widgets.Received(1).OpenDialogue(dialogue, false, target);
    }

    [TestMethod]
    public void MenagerieObelisk_RestoresSummoningPoints()
    {
        var target = Substitute.For<IGameObject>();
        target.Id.Returns(44837);
        var owner = Substitute.For<ICharacter>();
        var stats = Substitute.For<ICharacterStatistics>();
        stats.HealSkill(StatisticsConstants.Summoning, 99).Returns(15);
        owner.Statistics.Returns(stats);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var obelisk = ConstructionTestDefinitions.Furniture("MiniObelisk", 44837, 15236, 75,
            [], [], 0, 2347, 8794, 1600, "MenagerieObelisk");
        houses.FindInstalledFurniture(owner, target).Returns(obelisk);
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
        var script = new HouseMenagerieObeliskObject(interaction);
        script.Initialize(target);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);

        stats.Received(1).HealSkill(StatisticsConstants.Summoning, 99);
        owner.Received(1).SendChatMessage("A magical force restored your summoning.");
    }

    [TestMethod]
    public void ChapelMusical_RespondsToPlay()
    {
        var target = Substitute.For<IGameObject>();
        target.Id.Returns(13216);
        var owner = Substitute.For<ICharacter>();
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var organ = ConstructionTestDefinitions.Furniture("ChapelOrgan", 13216, 8081, 69,
            [], [], 0, 2347, 8794, 1240, "ChapelMusical",
            Content: new ConstructionFurnitureContent([], InteractionMessage: "You play a tune on the organ."));
        houses.FindInstalledFurniture(owner, target).Returns(organ);
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
        var script = new HouseChapelMusicalObject(interaction);
        script.Initialize(target);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);

        owner.Received(1).SendChatMessage("You play a tune on the organ.");
    }

    [TestMethod]
    public void BookcaseAndThroneLever_RespondToPrimaryInteractions()
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);

        var bookcase = ConstructionTestDefinitions.Furniture("WoodenBookcase", 13597, 8319, 4, [], [], 0, 2347, 8794, 115, "Bookcase");
        houses.FindInstalledFurniture(owner, target).Returns(bookcase);
        var bookcaseScript = new HouseBookcaseObject(interaction);
        bookcaseScript.Initialize(target);
        bookcaseScript.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("You browse the bookcase; it is neatly stocked with Construction manuals and quest volumes.");

        var lever = ConstructionTestDefinitions.Furniture("OakLever", 13674, 8364, 68, [], [], 0, 2347, 8794, 80, "ThroneLever");
        houses.FindInstalledFurniture(owner, target).Returns(lever);
        var leverScript = new HouseThroneLeverObject(interaction);
        leverScript.Initialize(target);
        leverScript.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("You pull the lever, but the central floor trap is not armed.");
    }

    [TestMethod]
    public void ClockmakingBench4_OffersClockworkAndToys()
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var (dialogue, accessor, widget) = SetUpDialogue(owner, target);
        var page2 = new DefaultDialogueScript(accessor);
        page2.Initialize(widget);
        owner.ServiceProvider.GetService(typeof(DefaultDialogueScript)).Returns(_ => dialogue, _ => page2);
        owner.Widgets.OpenDialogue(Arg.Any<DefaultDialogueScript>(), false, target).Returns(true);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var bench = ConstructionTestDefinitions.Furniture("ClockmakingBench4", 13712, 8383, 42, [], [], 0, 2347, 8794, 120,
            "ClockmakingBench", PredecessorKey: "ClockmakingBench3",
            Content: new ConstructionFurnitureContent([], ClockworkProducts:
            [
                new(7759, "Toy soldier"),
                new(7763, "Toy doll"),
                new(7767, "Toy mouse"),
                new(7771, "Clockwork cat")
            ]));
        houses.FindInstalledFurniture(owner, target).Returns(bench);
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
        var crafting = Substitute.For<Hagalaz.Game.Scripts.Skills.Crafting.ICraftingSkillService>();
        var script = new HouseClockmakingBenchObject(interaction, houses, crafting);
        script.Initialize(target);

        script.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        dialogue.PerformDialogueOptionClick("Next page");
        page2.PerformDialogueOptionClick("Clockwork cat");

        crafting.Received(1).MakeClockworkToy(owner, 7771);
    }

    [TestMethod]
    public void GamesRoomAndDungeonDoors_RespondToPrimaryInteractions()
    {
        var target = Substitute.For<IGameObject>();
        var owner = Substitute.For<ICharacter>();
        var stats = Substitute.For<ICharacterStatistics>();
        stats.GetSkillLevel(StatisticsConstants.Ranged).Returns(99);
        owner.Statistics.Returns(stats);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var catalog = Substitute.For<IConstructionCatalog>();
        var kitchen = new KitchenSupplies(Substitute.For<IItemBuilder>(), Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);

        var chest = ConstructionTestDefinitions.Furniture("OakPrizeChest", 13385, 8165, 34, [], [], 0, 2347, 8794, 260, "GamesPrizeChest");
        houses.FindInstalledFurniture(owner, target).Returns(chest);
        var gamesScript = new HouseGamesRoomObject(interaction);
        gamesScript.Initialize(target);
        gamesScript.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("The prize chest is currently empty.");

        var door = ConstructionTestDefinitions.Furniture("DungeonOakDoor", 13344, 8122, 74, [], [], 0, 2347, 8794, 600, "DungeonDoor", CompanionObjectId: 13345);
        houses.FindInstalledFurniture(owner, target).Returns(door);
        var doorScript = new HouseDungeonDoorObject(interaction);
        doorScript.Initialize(target);
        doorScript.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("The dungeon door is unlocked while challenge mode is off.");

        var petHouse = ConstructionTestDefinitions.Furniture("NaturalPetHouse", 44833, 15232, 92, [], [], 0, 2347, 8794, 1560, "MenageriePetHouse",
            Content: new ConstructionFurnitureContent([], StorageCapacity: 15));
        houses.FindInstalledFurniture(owner, target).Returns(petHouse);
        var petScript = new HouseMenageriePetObject(interaction);
        petScript.Initialize(target);
        petScript.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("This pet house can hold up to 15 pets, but you do not have a pet following you to store.");

        var feeder = ConstructionTestDefinitions.Furniture("OakPetFeeder", 44834, 15233, 37, [], [], 0, 2347, 8794, 120, "MenageriePetFeeder");
        houses.FindInstalledFurniture(owner, target).Returns(feeder);
        petScript.OnCharacterClickPerform(owner, GameObjectClickType.Option1Click);
        owner.Received(1).SendChatMessage("The pet feeder is clean and ready for your house pets.");
    }

    private static (DefaultDialogueScript Dialogue, ICharacterContextAccessor Accessor, IWidget Widget, IItemService Items, InteractiveDialogueScript Products) SetUpProductDialogue(
        ICharacter owner, IGameObject target)
    {
        var (dialogue, accessor, widget) = SetUpDialogue(owner, target);
        var itemService = Substitute.For<IItemService>();
        var products = new InteractiveDialogueScript(accessor, itemService, Substitute.For<IWidgetOptionBuilder>());
        owner.ServiceProvider.GetService(typeof(InteractiveDialogueScript)).Returns(products);
        owner.Widgets.GetOpenWidget((int)DialogueInterfaces.InteractiveChatBox).Returns(widget);
        return (dialogue, accessor, widget, itemService, products);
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
