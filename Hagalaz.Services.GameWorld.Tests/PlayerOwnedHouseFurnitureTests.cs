using AutoMapper;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Characters.Messages;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Builders.HitSplat;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Logic.Dehydrations;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Scripts;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Configuration;
using Hagalaz.Services.GameWorld.Builders;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Data.Model;
using Hagalaz.Services.GameWorld.Logic.Characters;
using Hagalaz.Services.GameWorld.Logic.Characters.Model;
using Hagalaz.Services.GameWorld.Logic.Dehydrators;
using Hagalaz.Services.GameWorld.Model.Creatures;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Model.Maps.GameObjects;
using Hagalaz.Services.GameWorld.Plugins;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;
using Hagalaz.Services.GameWorld.Store;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;
using static Hagalaz.Services.GameWorld.Tests.PlayerOwnedHouseTestData;
using Fixture = Hagalaz.Services.GameWorld.Tests.PlayerOwnedHouseTestData.Fixture;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class PlayerOwnedHouseFurnitureTests
{
    [TestMethod]
    public async Task Building_RejectsPartialCostAndProjectsCommittedChairChangesOnce()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var character = fixture.AddPlayer(player, 1, 1000, PlayerOwnedHouseTestData.StarterPlan);
        fixture.Houses.QueueAction(character, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => character.Location.Dimension != 0);
        var gardenDoor = fixture.Find(character, 31, 27, 15313);
        fixture.MoveNear(character, gardenDoor);
        fixture.BuildRoom(character, gardenDoor, "Parlour", 0);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreEqual(0, character.Inventory.Items.GetCountById(995));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var hotspot = fixture.Find(character, 36, 27, 15412);
        fixture.MoveNear(character, hotspot);
        fixture.Give(character, 960, 2);
        fixture.Give(character, 2347, 1);
        fixture.Give(character, 1539, 2);
        fixture.QueueFurnitureAction(character, hotspot, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual((2, 2), (character.Inventory.Items.GetCountById(960), character.Inventory.Items.GetCountById(1539)));
        Assert.IsTrue(character.Inventory.TryRemoveItemExact(player.Builder.Create().WithId(1539).WithCount(1).Build()));
        fixture.Give(character, 8794, 1);
        fixture.QueueFurnitureAction(character, hotspot, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual((2, 1), (character.Inventory.Items.GetCountById(960), character.Inventory.Items.GetCountById(1539)));
        Assert.AreEqual(0d, character.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        CharacterModel? captured = null;
        (double Experience, int Planks, int IronNails, int SteelNails) progressAtSnapshot = default;
        var houseSnapshot = new PlayerOwnedHouseSnapshot();
        fixture.Dehydration.Dehydrate(character).Returns(_ =>
        {
            progressAtSnapshot = (character.Statistics.GetSkillExperience(StatisticsConstants.Construction), character.Inventory.Items.GetCountById(960),
                character.Inventory.Items.GetCountById(1539), character.Inventory.Items.GetCountById(4820));
            captured = houseSnapshot.Dehydrate(character, new CharacterModel());
            return captured;
        });

        fixture.Give(character, 4820, 1);
        character.EventManager.ClearReceivedCalls();
        fixture.Dehydration.ClearReceivedCalls();
        fixture.QueueFurnitureAction(character, hotspot, BuildFurniture, 8309);
        fixture.QueueFurnitureAction(character, hotspot, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        Received.InOrder(() =>
        {
            character.EventManager.SendEvent(Arg.Any<InventoryChangedEvent>());
            character.OnSkillExperienceGain(StatisticsConstants.Construction, 66d);
            fixture.Dehydration.Dehydrate(character);
        });
        Assert.AreEqual((66d, 0, 0, 0), progressAtSnapshot);
        Assert.AreEqual("CrudeWoodenChair", captured?.HousePlan?.Rooms.Single(room => room.RoomKey == "Parlour").Furnishings.Single().RecipeKey);
        Assert.AreSame(hotspot, fixture.Find(character, 36, 27, 15412));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        var chair = fixture.Find(character, 36, 27, 13581);
        Assert.AreEqual(66d, character.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.AreEqual((0, 0, 0), (character.Inventory.Items.GetCountById(960), character.Inventory.Items.GetCountById(1539),
            character.Inventory.Items.GetCountById(4820)));

        fixture.Houses.QueueAction(character, chair, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        Assert.AreEqual(new ConstructionFurnitureKey("CrudeWoodenChair"), fixture.Houses.FindInstalledFurniture(character, chair)?.Key);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreSame(hotspot, fixture.Find(character, 36, 27, 15412));
        Assert.IsNull(fixture.Houses.FindInstalledFurniture(character, chair));
        Assert.AreEqual(66d, character.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var exit = fixture.Find(character, 27, 27, 13405);
        fixture.MoveNear(character, exit);
        fixture.Houses.QueueAction(character, exit, Leave);
        await fixture.TickUntil(() => character.Location.Dimension == 0);
        Assert.AreEqual((2953, 3224, 0), (character.Location.X, character.Location.Y, character.Location.Z));
        Assert.IsNull(fixture.Visits.SnapshotReturnTile(character));
    }

    [TestMethod]
    public async Task Building_SavesAndProjectsTheStagedPlanWhenLevelUpNotificationThrows()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, ParlourPlan);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var hotspot = fixture.Find(owner, 36, 27, 15412);
        fixture.MoveNear(owner, hotspot);
        fixture.Give(owner, 960, 2);
        fixture.Give(owner, 1539, 2);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, 17);

        PlayerOwnedHousePlan? planAtLevelUp = null;
        var levelUps = 0;
        var events = new InMemoryEventBus();
        events.Listen<SkillLevelUpEvent>(_ =>
        {
            planAtLevelUp = ((IPlayerOwnedHouseOwner)owner).HousePlan;
            levelUps++;
            throw new InvalidOperationException("Level-up notification failed.");
        });
        owner.EventManager.Returns(events);
        CharacterModel? captured = null;
        var binding = new PlayerOwnedHouseSnapshot();
        fixture.Dehydration.Dehydrate(owner).Returns(_ => captured = binding.Dehydrate(owner, new CharacterModel()));

        fixture.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Saves.Count > 0 || fixture.Scheduler.Tasks.Count == 0);

        Assert.AreEqual(1, levelUps);
        var parlour = planAtLevelUp?.Rooms.Single(room => room.RoomKey == "Parlour");
        Assert.AreEqual("CrudeWoodenChair", parlour?.Furnishings.SingleOrDefault()?.RecipeKey);
        Assert.AreSame(planAtLevelUp, captured?.HousePlan);
        Assert.AreEqual(83d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.AreEqual((0, 0), (owner.Inventory.Items.GetCountById(960), owner.Inventory.Items.GetCountById(1539)));
        Assert.HasCount(1, fixture.Saves);
        Assert.AreSame(hotspot, fixture.Find(owner, 36, 27, 15412));

        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(13581, fixture.Find(owner, 36, 27, 13581).Id);
        Assert.HasCount(1, fixture.Saves);
    }

    [TestMethod]
    public async Task ParlourFireplaceUsesTheExistingRecipeAndProjectsAfterReentry()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, ParlourPlan);
        owner.Statistics.AddExperience(StatisticsConstants.Construction, 200);
        fixture.Give(owner, 1761, 3);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);

        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var hotspot = fixture.Find(owner, 35, 31, 15418);
        fixture.MoveNear(owner, hotspot);
        CollectionAssert.Contains(fixture.FindFurnitureProducts(owner, hotspot, BuildFurniture).ToArray(), 8325);
        fixture.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8325);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(1761));
        Assert.AreEqual(13609, fixture.Find(owner, 35, 31, 13609).Id);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var fireplace = fixture.Find(owner, 35, 31, 13609);
        fixture.MoveNear(owner, fireplace);
        var installed = fixture.Houses.FindInstalledFurniture(owner, fireplace);
        Assert.AreEqual(new ConstructionFurnitureKey("ClayFireplace"), installed?.Key);

        var objects = new GameObjectService(fixture.Maps, Substitute.For<IGameObjectDefinitionRepository>(),
            Substitute.For<ITypeProvider<GameObjectDefinition>>());
        objects.UpdateGameObject(new GameObjectUpdate { Instance = fireplace, Id = 13610, Rotation = fireplace.Rotation });

        Assert.AreSame(fireplace, fixture.Find(owner, 35, 31, 13610));
        Assert.AreSame(installed, fixture.Houses.FindInstalledFurniture(owner, fireplace));
    }

    [TestMethod]
    public async Task Enter_UsesCatalogMarkerForTheSavedHotspotKey()
    {
        using var fixture = new Fixture(swapChairMarkers: true);
        using var player = CreatePlayer();
        var plan = ParlourPlan;
        var furnished = plan.Rooms[1] with { Furnishings = [new("ChairEast", "CrudeWoodenChair")] };
        var owner = fixture.AddPlayer(player, 1, 0, plan with { Rooms = plan.Rooms.SetItem(1, furnished) });
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var chair = fixture.Find(owner, 34, 28, 13581);
        fixture.MoveNear(owner, chair);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, chair, RemoveFurniture));
        Assert.AreEqual(15412, fixture.Find(owner, 36, 27, 15412).Id);
    }

    [TestMethod]
    public async Task ParlourFurnishingsProjectAndPersistAllTheirPieces()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, ParlourPlan);
        owner.Statistics.AddExperience(StatisticsConstants.Construction, 300);
        fixture.Give(owner, 8790, 5);
        fixture.Give(owner, 960, 3);
        fixture.Give(owner, 1539, 3);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8510, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var corner = Objects(15415)[0];
        fixture.MoveNear(owner, corner);
        fixture.QueueFurnitureAction(owner, corner, BuildFurniture, 8316);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(3, owner.Inventory.Items.GetCountById(8790));
        Assert.HasCount(4, Objects(13588));
        Assert.HasCount(8, Objects(13589));
        Assert.HasCount(4, Objects(13590));
        var placedCorner = Objects(13588).Single(piece => piece.Location.Equals(corner.Location));
        Assert.AreEqual(corner.Rotation, placedCorner.Rotation);

        var bookcaseSpace = Objects(15416)[0];
        fixture.MoveNear(owner, bookcaseSpace);
        fixture.QueueInstallFlatpack(owner, bookcaseSpace, 8510);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(2, Objects(13597));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8510));

        var curtainSpace = Objects(15419)[0];
        fixture.MoveNear(owner, curtainSpace);
        fixture.QueueFurnitureAction(owner, curtainSpace, BuildFurniture, 8322);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(8, Objects(13603));

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        Assert.HasCount(4, Objects(13588));
        Assert.HasCount(8, Objects(13589));
        Assert.HasCount(4, Objects(13590));
        Assert.HasCount(2, Objects(13597));
        Assert.HasCount(8, Objects(13603));

        var edge = Objects(13589)[0];
        fixture.MoveNear(owner, edge);
        fixture.Houses.QueueAction(owner, edge, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 4);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(Objects(13588).Concat(Objects(13589)).Concat(Objects(13590)));
        Assert.HasCount(16, Objects(15413).Concat(Objects(15414)).Concat(Objects(15415)));
        Assert.HasCount(2, Objects(13597));
        Assert.HasCount(8, Objects(13603));

        IGameObject[] Objects(int id) => fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!
            .FindAllGameObjects().Where(obj => obj.Id == id).ToArray();
    }

    [TestMethod]
    public async Task ChairChoices_CheckLevelAndRestoreIndependentHotspotsOnReentry()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, ParlourPlan);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 960, 2);
        fixture.Give(owner, 1539, 2);
        fixture.Give(owner, 8778, 2);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var west = fixture.Find(owner, 34, 28, 15410);
        fixture.MoveNear(owner, west);
        fixture.QueueFurnitureAction(owner, west, BuildFurniture, 8312);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(2, owner.Inventory.Items.GetCountById(8778));
        Assert.IsEmpty(fixture.Saves);

        fixture.QueueFurnitureAction(owner, west, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 19);
        var northEast = fixture.Find(owner, 37, 28, 15411);
        fixture.MoveNear(owner, northEast);
        fixture.QueueFurnitureAction(owner, northEast, BuildFurniture, 8312);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(186d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var crude = fixture.Find(owner, 34, 28, 13581);
        fixture.MoveNear(owner, crude);
        fixture.Houses.QueueAction(owner, crude, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(15410, fixture.Find(owner, 34, 28, 15410).Id);
        Assert.AreEqual(13584, fixture.Find(owner, 37, 28, 13584).Id);
        Assert.AreEqual(15412, fixture.Find(owner, 36, 27, 15412).Id);
        Assert.AreEqual(186d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
    }

    [TestMethod]
    public async Task Workshop_RequiresTheInstalledPredecessorAndPublishesOnlyAfterSave()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseTestData.StarterPlan);
        var houseOwner = (IPlayerOwnedHouseOwner)owner;
        var plan = houseOwner.HousePlan!;
        houseOwner.HousePlan = plan with
        {
            Rooms = plan.Rooms.Add(new HouseRoomPlacement(new HouseRoomPosition(3, 4, 0), "Workshop", 0, []))
        };
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 77);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8778, 10);
        fixture.Give(owner, 2353, 3);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var hotspot = fixture.Find(owner, 27, 36, 15439);
        fixture.MoveNear(owner, hotspot);
        CollectionAssert.AreEqual(new[] { 8375, 8377 }, fixture.FindFurnitureProducts(owner, hotspot, BuildFurniture).ToArray());
        fixture.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8378);
        fixture.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8377);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(10, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(3, owner.Inventory.Items.GetCountById(2353));

        fixture.Give(owner, 2353, 3);
        fixture.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8377);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreSame(hotspot, fixture.Find(owner, 27, 36, 15439));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var steel = fixture.Find(owner, 27, 36, 13706);
        CollectionAssert.AreEqual(new[] { 8378 }, fixture.FindFurnitureProducts(owner, steel, UpgradeFurniture).ToArray());
        fixture.QueueFurnitureAction(owner, steel, UpgradeFurniture, 8379);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);

        fixture.QueueFurnitureAction(owner, steel, UpgradeFurniture, 8378);
        fixture.QueueFurnitureAction(owner, steel, UpgradeFurniture, 8378);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        Assert.AreSame(steel, fixture.Find(owner, 27, 36, 13706));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var vice = fixture.Find(owner, 27, 36, 13707);
        fixture.QueueFurnitureAction(owner, vice, UpgradeFurniture, 8379);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(2353));
        Assert.AreEqual(720d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.AreEqual("WorkbenchWithLathe", houseOwner.HousePlan!.Rooms.Single(room => room.RoomKey == "Workshop").Furnishings.Single().RecipeKey);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var lathe = fixture.Find(owner, 27, 36, 13708);
        fixture.MoveNear(owner, lathe);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, lathe, RemoveFurniture));

        exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        lathe = fixture.Find(owner, 27, 36, 13708);
        fixture.MoveNear(owner, lathe);
        fixture.Houses.QueueAction(owner, lathe, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 4);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(15439, fixture.Find(owner, 27, 36, 15439).Id);
        Assert.AreEqual(15440, fixture.Find(owner, 27, 35, 15440).Id);
        Assert.IsEmpty(houseOwner.HousePlan!.Rooms.Single(room => room.RoomKey == "Workshop").Furnishings);
    }

    [TestMethod]
    public async Task Flatpacks_UseInstalledWorkbenchAndInstallOnlyIntoAnEmptyCompatibleHotspot()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, ParlourPlan);
        var houseOwner = (IPlayerOwnedHouseOwner)owner;
        var plan = houseOwner.HousePlan!;
        houseOwner.HousePlan = plan with
        {
            Rooms = plan.Rooms.Add(new HouseRoomPlacement(new HouseRoomPosition(3, 4, 0), "Workshop", 0,
                [new HouseFurnishing("Workbench", "WorkbenchWithLathe")]))
        };
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 50);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8778, 4);
        fixture.Give(owner, 8782, 4);
        fixture.Give(owner, 8496, 1);
        fixture.Give(owner, 960, owner.Inventory.Items.FreeSlots);
        Assert.AreEqual(0, owner.Inventory.Items.FreeSlots);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var bench = fixture.Find(owner, 27, 36, 13708);
        fixture.MoveNear(owner, bench);
        var products = fixture.FindFurnitureProducts(owner, bench, MakeFlatpack);
        Assert.IsTrue(products.Contains(8315));
        Assert.IsTrue(products.Contains(8247));

        const int product = 8315;
        const int flatpack = 8508;
        fixture.MoveNear(owner, fixture.Find(owner, 27, 27, 13405));
        fixture.QueueFurnitureAction(owner, bench, MakeFlatpack, product);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        fixture.MoveNear(owner, bench);
        fixture.QueueFurnitureAction(owner, bench, MakeFlatpack, product);
        fixture.QueueFurnitureAction(owner, bench, MakeFlatpack, product);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(flatpack));
        Assert.AreEqual(280d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var chairSpace = fixture.Find(owner, 34, 28, 15410);
        fixture.MoveNear(owner, chairSpace);
        CollectionAssert.Contains(fixture.FindFurnitureProducts(owner, chairSpace, InstallFlatpack).ToArray(), flatpack);
        fixture.QueueInstallFlatpack(owner, chairSpace, flatpack);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(2, fixture.Saves);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var chair = fixture.Find(owner, 34, 28, 13587);
        fixture.MoveNear(owner, chair);
        Assert.IsEmpty(fixture.Houses.FindFurnitureChoices(owner, chair, InstallFlatpack));
        Assert.IsEmpty(fixture.FindFurnitureProducts(owner, chair, InstallFlatpack));
        fixture.QueueInstallFlatpack(owner, chair, flatpack);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(2, fixture.Saves);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(flatpack));
        Assert.AreEqual(280d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
    }

    [TestMethod]
    public async Task StarterGarden_PlantBuildCommitsOnceAndPreservesTheExit()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, StarterPlan);
        fixture.Give(owner, 8431, 1);
        fixture.Give(owner, 5333, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var marker = fixture.Find(owner, 27, 25, 15366);
        fixture.MoveNear(owner, marker);
        fixture.QueueFurnitureAction(owner, marker, BuildFurniture, 8180);
        fixture.QueueFurnitureAction(owner, marker, BuildFurniture, 8180);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreSame(marker, fixture.Find(owner, 27, 25, 15366));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8431));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(5331));
        Assert.AreEqual(31d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.AreEqual(31d, owner.Statistics.GetSkillExperience(StatisticsConstants.Farming));
        Assert.AreEqual(13431, fixture.Find(owner, 27, 25, 13431).Id);
        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);

        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        Assert.AreEqual(13431, fixture.Find(owner, 27, 25, 13431).Id);
    }

    [TestMethod]
    public async Task GardenTreeHotspotsUseIndependentVariantsForTheSamePreview()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, StarterPlan);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 5);
        fixture.Give(owner, 8417, 2);
        fixture.Give(owner, 5334, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        foreach (var (index, position) in new[] { (X: 25, Y: 29, Marker: 15362), (X: 30, Y: 30, Marker: 15363) }.Index())
        {
            var marker = fixture.Find(owner, position.X, position.Y, position.Marker);
            fixture.MoveNear(owner, marker);
            var choice = fixture.Houses.FindFurnitureChoices(owner, marker, BuildFurniture).Single();
            Assert.AreEqual(8173, choice.PreviewItemId);
            fixture.Houses.QueueFurnitureChoice(owner, marker, BuildFurniture, choice.Key);
            await fixture.TickUntil(() => fixture.Saves.Count == index + 1);
            fixture.Acknowledge();
            await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        }

        Assert.AreEqual(13411, fixture.Find(owner, 25, 29, 13411).Id);
        Assert.AreEqual(13418, fixture.Find(owner, 30, 30, 13418).Id);
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(5331));
    }

    [TestMethod]
    public async Task HallStaircase_BuildsAndTraversesAnUpperHallAcrossReentry()
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var plan = StarterPlan with { Rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "SkillHall", 0, [])) };
        var owner = fixture.AddPlayer(player, 1, 15000, plan);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 27);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, StatisticsHelpers.ExperienceForLevel(27));
        fixture.Give(owner, 8778, 10);
        fixture.Give(owner, 2353, 4);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var marker = fixture.Find(owner, 27, 35, 15380);
        fixture.MoveNear(owner, marker);
        fixture.QueueFurnitureAction(owner, marker, BuildFurniture, 8249);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var lower = fixture.Find(owner, 27, 35, 13497);
        var upperRoom = fixture.Houses.FindRoomOptions(owner, lower, BuildRoom).Single();
        Assert.AreEqual((1, 0, "SkillHall"), (upperRoom.Floor, upperRoom.Rotation, upperRoom.RoomKey));
        fixture.Houses.QueueRoomAction(owner, lower, BuildRoom, upperRoom);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, lower, ClimbStairs));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(995));
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, lower, RemoveFurniture));
        fixture.Houses.QueueAction(owner, lower, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.Z == 1);
        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        var upper = region.FindGameObjects(27, 35, 1).Single(obj => obj.Id == 13498);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, upper, RemoveFurniture));
        fixture.Houses.QueueAction(owner, upper, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.Z == 0);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        lower = fixture.Find(owner, 27, 35, 13497);
        fixture.MoveNear(owner, lower);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, lower, ClimbStairs));
        var remove = fixture.Houses.FindRoomOptions(owner, lower, RemoveRoom).Single();
        Assert.AreEqual(1, remove.Floor);
        fixture.Houses.QueueRoomAction(owner, lower, RemoveRoom, remove);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        fixture.MoveNear(owner, lower);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, lower, RemoveFurniture));
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, lower, ClimbStairs));
    }

    [TestMethod]
    [DataRow(0, 14, 8276, 13507, 190, new[] { 554, 555, 556, 557 })]
    [DataRow(1, 44, 8277, 13508, 212, new[] { 559, 562, 564, 561 })]
    public async Task SkillHall_RuneCaseRechecksRunecraftingAndRewardsBothSkills(int floor, int level, int preview,
        int placedId, int constructionXp, int[] runes)
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var stairs = new HouseFurnishing("StairsOrRug", "OakStaircase");
        var plan = StarterPlan with
        {
            Rooms = StarterPlan.Rooms
                .Add(new(new(3, 4, 0), "SkillHall", 0, [stairs]))
                .Add(new(new(3, 4, 1), "SkillHall", 0, [stairs]))
        };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        var startingConstructionXp = StatisticsHelpers.ExperienceForLevel(41);
        var startingRuneXp = StatisticsHelpers.ExperienceForLevel(level);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, startingConstructionXp);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 41);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Runecrafting, startingRuneXp);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Runecrafting, level);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8780, 2);
        fixture.Give(owner, 1775, 2);
        foreach (var rune in runes)
            fixture.Give(owner, rune, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        if (floor == 1)
        {
            var entrance = fixture.Find(owner, 27, 35, 13497);
            fixture.MoveNear(owner, entrance);
            fixture.Houses.QueueAction(owner, entrance, ClimbStairs);
            await fixture.TickUntil(() => owner.Location.Z == floor);
        }

        var marker = fixture.Find(owner, 24, 38, 15386, floor);
        fixture.MoveNear(owner, marker);
        var choice = fixture.Houses.FindFurnitureChoices(owner, marker, BuildFurniture).Single(recipe => recipe.PreviewItemId == preview);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Runecrafting, level - 1);
        Assert.DoesNotContain(preview, fixture.FindFurnitureProducts(owner, marker, BuildFurniture));
        fixture.Houses.QueueFurnitureChoice(owner, marker, BuildFurniture, choice.Key);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(2, owner.Inventory.Items.GetCountById(8780));

        owner.Statistics.SetSkillLevel(StatisticsConstants.Runecrafting, level);
        fixture.Houses.QueueFurnitureChoice(owner, marker, BuildFurniture, choice.Key);
        fixture.Houses.QueueFurnitureChoice(owner, marker, BuildFurniture, choice.Key);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.AreEqual(placedId, fixture.Find(owner, 24, 38, placedId, floor).Id);
        Assert.AreEqual(15386, fixture.Find(owner, 24, 38, 15386, 1 - floor).Id);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8780));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(1775));
        foreach (var rune in runes)
            Assert.AreEqual(0, owner.Inventory.Items.GetCountById(rune));
        Assert.AreEqual(startingConstructionXp + constructionXp, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.AreEqual(startingRuneXp + 25, owner.Statistics.GetSkillExperience(StatisticsConstants.Runecrafting));
    }

    [TestMethod]
    [DataRow(67, 8258, 13503, 3420, 1040)]
    [DataRow(97, 8259, 13505, 8786, 4400)]
    public async Task SpiralStaircase_ChargesEachFloorAndRollsBackIncompleteRoomBuild(int level, int preview, int stairsId, int blockId, int xp)
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var plan = StarterPlan with { Rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "SkillHall", 0, [])) };
        var owner = fixture.AddPlayer(player, 1, 22500, plan);
        var constructionLevel = Math.Max(70, level);
        var startingXp = StatisticsHelpers.ExperienceForLevel(constructionLevel);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, constructionLevel);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, startingXp);
        fixture.Give(owner, 8780, 10);
        fixture.Give(owner, blockId, 7);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var marker = fixture.Find(owner, 27, 35, 15380);
        fixture.MoveNear(owner, marker);
        fixture.QueueFurnitureAction(owner, marker, BuildFurniture, preview);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(blockId));
        Assert.AreEqual(startingXp + xp, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var lower = fixture.Find(owner, 27, 35, stairsId);
        var room = fixture.Houses.FindRoomOptions(owner, lower, BuildRoom).Single();
        fixture.Give(owner, 8780, 10);
        fixture.Give(owner, blockId, 6);
        fixture.Houses.QueueRoomAction(owner, lower, BuildRoom, room);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);
        Assert.AreEqual(22500, owner.Inventory.Items.GetCountById(995));
        Assert.AreEqual(10, owner.Inventory.Items.GetCountById(8780));
        Assert.AreEqual(6, owner.Inventory.Items.GetCountById(blockId));
        Assert.AreEqual(startingXp + xp, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, lower, ClimbStairs));

        fixture.Give(owner, blockId, 1);
        fixture.Houses.QueueRoomAction(owner, lower, BuildRoom, room);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, lower, ClimbStairs));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(7500, owner.Inventory.Items.GetCountById(995));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8780));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(blockId));
        Assert.AreEqual(startingXp + 2 * xp, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        fixture.Houses.QueueAction(owner, lower, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.Z == 1);
        var upper = fixture.Find(owner, 27, 35, stairsId, floor: 1);
        fixture.Houses.QueueAction(owner, upper, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.Z == 0);

        var surfaceRegion = owner.Location.RegionId;
        fixture.Give(owner, 8780, 10);
        fixture.Give(owner, blockId, 7);
        var basementRoom = fixture.Houses.FindRoomOptions(owner, lower, BuildRoom, HouseStairDirection.Down).Single();
        Assert.AreEqual(("DungeonStairs", -1), (basementRoom.RoomKey, basementRoom.Floor));
        fixture.Houses.QueueRoomAction(owner, lower, BuildRoom, basementRoom);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, lower, ClimbStairs, HouseStairDirection.Down));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(995));
        Assert.AreEqual(startingXp + 3 * xp, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, lower, ClimbStairs, HouseStairDirection.Up));
        CollectionAssert.AreEquivalent(new[] { -1, 1 }, fixture.Houses.FindRoomOptions(owner, lower, RemoveRoom)
            .Select(option => option.Floor).ToArray());

        fixture.Houses.QueueAction(owner, lower, ClimbStairs, HouseStairDirection.Down);
        await fixture.TickUntil(() => owner.Location.RegionId != surfaceRegion);
        var basementStairs = fixture.Find(owner, 27, 35, stairsId);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, basementStairs, ClimbStairs, HouseStairDirection.Down));
        fixture.Houses.QueueAction(owner, basementStairs, ClimbStairs, HouseStairDirection.Up);
        await fixture.TickUntil(() => owner.Location.RegionId == surfaceRegion);
    }

    [TestMethod]
    public async Task DescendingStraightStairs_ReopenWithAMatchingReturnStair()
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var plan = StarterPlan with { Rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "SkillHall", 0, [])) };
        var owner = fixture.AddPlayer(player, 1, 7500, plan);
        var startingXp = StatisticsHelpers.ExperienceForLevel(70);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 70);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, startingXp);
        fixture.Give(owner, 8778, 10);
        fixture.Give(owner, 2353, 4);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var marker = fixture.Find(owner, 27, 35, 15380);
        fixture.MoveNear(owner, marker);
        fixture.Houses.QueueFurnitureChoice(owner, marker, BuildFurniture, new("OakStaircase"), descends: true);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var downward = fixture.Find(owner, 27, 35, 13498);
        Assert.IsEmpty(fixture.Houses.FindRoomOptions(owner, downward, BuildRoom, HouseStairDirection.Up));
        var room = fixture.Houses.FindRoomOptions(owner, downward, BuildRoom).Single();
        Assert.AreEqual(("DungeonStairs", -1), (room.RoomKey, room.Floor));
        fixture.Houses.QueueRoomAction(owner, downward, BuildRoom, room);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(995));
        Assert.AreEqual(startingXp + 680, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var groundRegion = owner.Location.RegionId;
        downward = fixture.Find(owner, 27, 35, 13498);
        fixture.MoveNear(owner, downward);
        fixture.Houses.QueueAction(owner, downward, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.RegionId != groundRegion);
        var upward = fixture.Find(owner, 27, 35, 13497);
        fixture.Houses.QueueAction(owner, upward, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.RegionId == groundRegion);
    }

    [TestMethod]
    public async Task UpperHall_DoorwayBuildRequiresSupportAndPreservesStairAccessAcrossReentry()
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var stair = new HouseFurnishing("StairsOrRug", "OakStaircase");
        var plan = StarterPlan with
        {
            Rooms =
            [
                .. StarterPlan.Rooms,
                new(new(3, 4, 0), "SkillHall", 0, [stair]),
                new(new(4, 4, 0), "SkillHall", 0, []),
                new(new(3, 4, 1), "SkillHall", 0, [stair])
            ]
        };
        var owner = fixture.AddPlayer(player, 1, 15000, plan);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 35);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, StatisticsHelpers.ExperienceForLevel(35));
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var lower = fixture.Find(owner, 27, 35, 13497);
        fixture.MoveNear(owner, lower);
        fixture.Houses.QueueAction(owner, lower, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.Z == 1);

        var unsupportedDoor = fixture.Find(owner, 27, 39, 15308, floor: 1);
        fixture.MoveNear(owner, unsupportedDoor);
        Assert.IsEmpty(fixture.Houses.FindRoomOptions(owner, unsupportedDoor, BuildRoom));
        var doorway = fixture.Find(owner, 31, 35, 15307, floor: 1);
        fixture.MoveNear(owner, doorway);
        var build = fixture.Houses.FindRoomOptions(owner, doorway, BuildRoom).Single(option => option.Rotation == 1);
        Assert.AreEqual((4, 4, 1, "SkillHall"), (build.X, build.Y, build.Floor, build.RoomKey));
        fixture.Houses.QueueRoomAction(owner, doorway, BuildRoom, build);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreSame(doorway, fixture.Find(owner, 31, 35, 15307, floor: 1));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        Assert.IsFalse(region.FindGameObjects(31, 35, 1).Any(obj => obj.Id == 15307));
        Assert.IsFalse(region.FindGameObjects(32, 35, 1).Any(obj => obj.Id is 15307 or 15308));
        var emptyStairMarker = fixture.Find(owner, 35, 35, 15381, floor: 1);
        fixture.MoveNear(owner, emptyStairMarker);
        Assert.IsEmpty(fixture.Houses.FindFurnitureChoices(owner, emptyStairMarker, BuildFurniture));

        var upperStairs = fixture.Find(owner, 27, 35, 13498, floor: 1);
        fixture.MoveNear(owner, upperStairs);
        fixture.Houses.QueueAction(owner, upperStairs, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.Z == 0);
        Assert.IsEmpty(fixture.Houses.FindRoomOptions(owner, lower, RemoveRoom));

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        var removals = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom);
        Assert.IsFalse(removals.Any(option => option.X == 4 && option.Y == 4 && option.Floor == 0));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(995));
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        Assert.AreEqual(15381, fixture.Find(owner, 35, 35, 15381, floor: 1).Id);
        region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        Assert.IsFalse(region.FindGameObjects(31, 35, 1).Any(obj => obj.Id == 15307));

        exit = fixture.Find(owner, 27, 27, 13405);
        var remove = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Single(option => option.Floor == 1);
        fixture.Houses.QueueRoomAction(owner, exit, RemoveRoom, remove);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(15307, fixture.Find(owner, 31, 35, 15307, floor: 1).Id);
        Assert.AreEqual(15380, fixture.Find(owner, 35, 35, 15380).Id);
    }

    [TestMethod]
    [DataRow("Garden", 4, 3, 2, 15361, "GardenExitPortal")]
    [DataRow("FormalGarden", 3, 4, 0, 15368, "FormalGardenExitPortal")]
    public async Task ExtraGardenExitBuildsPersistsAndCanBeRemovedWithoutChangingTheStarterExit(
        string room, int roomX, int roomY, int rotation, int markerId, string recipeKey)
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = StarterPlan with { Rooms = StarterPlan.Rooms.Add(new(new(roomX, roomY, 0), room, (byte)rotation, [])) };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        fixture.Give(owner, 2351, 10);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var starterExit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, starterExit);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, starterExit, RemoveFurniture));
        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        var marker = region.FindAllGameObjects().Single(obj => obj.Id == markerId);
        var (x, y) = (marker.Location.RegionLocalX, marker.Location.RegionLocalY);
        fixture.MoveNear(owner, marker);
        var choice = fixture.Houses.FindFurnitureChoices(owner, marker, BuildFurniture).Single();
        Assert.AreEqual(recipeKey, choice.Key.Value);
        fixture.Houses.QueueFurnitureChoice(owner, marker, BuildFurniture, choice.Key);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, marker, Leave));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(2351));
        Assert.AreEqual(100d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        var extraExit = fixture.Find(owner, x, y, 13405);
        fixture.Houses.QueueAction(owner, extraExit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        Assert.AreEqual((2953, 3224), (owner.Location.X, owner.Location.Y));

        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        extraExit = fixture.Find(owner, x, y, 13405);
        fixture.MoveNear(owner, extraExit);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, extraExit, Leave));
        fixture.Houses.QueueAction(owner, extraExit, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, extraExit, Leave));
        Assert.AreEqual(markerId, fixture.Find(owner, x, y, markerId).Id);
        starterExit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, starterExit);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, starterExit, Leave));
    }

    [TestMethod]
    [DataRow("Garden", 4, 3, 2, 15361)]
    [DataRow("FormalGarden", 3, 4, 0, 15368)]
    public async Task GardenDungeonEntrance_BuildsRoundTripInTheSameHouseDimension(string garden, int roomX, int roomY, int rotation, int markerId)
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var plan = StarterPlan with { Rooms = StarterPlan.Rooms.Add(new(new(roomX, roomY, 0), garden, (byte)rotation, [])) };
        var owner = fixture.AddPlayer(player, 1, 22500, plan);
        var startingXp = StatisticsHelpers.ExperienceForLevel(70);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 70);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, startingXp);
        fixture.Give(owner, 8786, 1);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var surface = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        var marker = surface.GetRegionPartByLocalPart(roomX, roomY, 0).FindAllGameObjects().Single(obj => obj.Id == markerId);
        fixture.MoveNear(owner, marker);
        var recipe = fixture.Houses.FindFurnitureChoices(owner, marker, BuildFurniture).Single(choice => choice.PreviewItemId == 8172);
        fixture.Houses.QueueFurnitureChoice(owner, marker, BuildFurniture, recipe.Key);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var entrance = fixture.Find(owner, marker.Location.RegionLocalX, marker.Location.RegionLocalY, 13409);
        var stairsRoom = fixture.Houses.FindRoomOptions(owner, entrance, BuildRoom).Single();
        Assert.AreEqual((roomX, roomY, -1, rotation, "DungeonStairs"),
            (stairsRoom.X, stairsRoom.Y, stairsRoom.Floor, stairsRoom.Rotation, stairsRoom.RoomKey));
        fixture.Houses.QueueRoomAction(owner, entrance, BuildRoom, stairsRoom);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, entrance, ClimbStairs));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.AreEqual(15000, owner.Inventory.Items.GetCountById(995));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8786));
        Assert.AreEqual(startingXp + 500, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, entrance, RemoveFurniture));

        fixture.Houses.QueueAction(owner, entrance, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.RegionId != surface.Id);
        Assert.AreEqual(surface.BaseLocation.Dimension, owner.Location.Dimension);
        Assert.IsTrue(fixture.Houses.IsInHouse(owner));
        var dungeon = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        var stairs = fixture.Find(owner, roomX * 8 + 3, roomY * 8 + 3, 13497);
        var doorway = fixture.Find(owner, roomX * 8 + 7, roomY * 8 + 3, 15317);
        fixture.MoveNear(owner, doorway);
        var options = fixture.Houses.FindRoomOptions(owner, doorway, BuildRoom);
        CollectionAssert.AreEquivalent(new[] { 1, 3 },
            options.Where(option => option.RoomKey == "DungeonCorridor").Select(option => option.Rotation).ToArray());
        var corridor = options.Single(option => option.RoomKey == "DungeonCorridor" && option.Rotation == 1);
        fixture.Houses.QueueRoomAction(owner, doorway, BuildRoom, corridor);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsFalse(dungeon.FindGameObjects(roomX * 8 + 7, roomY * 8 + 3, 0).Any(obj => obj.Id == 15317));

        doorway = fixture.Find(owner, (roomX + 1) * 8 + 7, roomY * 8 + 3, 15317);
        fixture.MoveNear(owner, doorway);
        fixture.BuildRoom(owner, doorway, "DungeonJunction", 0);
        await fixture.TickUntil(() => fixture.Saves.Count == 4);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(995));

        fixture.MoveNear(owner, stairs);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, stairs, RemoveFurniture));
        Assert.IsTrue(fixture.Maps.TrySuspendMapRegion(surface));
        fixture.Houses.QueueAction(owner, stairs, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.RegionId == surface.Id);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Cleanup.ProcessRegionsOnce(new Dictionary<int, ICharacter> { [1] = owner });
        Assert.IsFalse(fixture.Maps.FindAllDimensions().Any(dimension => dimension.Id == surface.BaseLocation.Dimension));

        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        entrance = fixture.Find(owner, marker.Location.RegionLocalX, marker.Location.RegionLocalY, 13409);
        fixture.MoveNear(owner, entrance);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, entrance, ClimbStairs));

        Assert.IsEmpty(fixture.Houses.FindRoomOptions(owner, entrance, RemoveRoom));
        exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        foreach (var (index, key) in new[] { "DungeonJunction", "DungeonCorridor", "DungeonStairs" }.Index())
        {
            var remove = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Single(option => option.Floor == -1);
            Assert.AreEqual(key, remove.RoomKey);
            fixture.Houses.QueueRoomAction(owner, exit, RemoveRoom, remove);
            await fixture.TickUntil(() => fixture.Saves.Count == index + 5);
            fixture.Acknowledge();
            await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        }

        fixture.MoveNear(owner, entrance);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, entrance, ClimbStairs));
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, entrance, RemoveFurniture));
    }

    [TestMethod]
    public async Task BasementDoorway_OffersOublietteAndRotatedTreasureRoomAtTheirLevels()
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var plan = StarterPlan with
        {
            Rooms =
            [
                .. StarterPlan.Rooms,
                new(new(3, 4, 0), "FormalGarden", 0, [new("Centrepiece", "FormalGardenDungeonEntrance")]),
                new(new(3, 4, -1), "DungeonStairs", 0, [new("StairsOrRug", "OakStaircase")])
            ]
        };
        var owner = fixture.AddPlayer(player, 1, 400000, plan);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, StatisticsHelpers.ExperienceForLevel(74));
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 74);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var surface = owner.Location.RegionId;
        var entrance = fixture.Find(owner, 27, 35, 13409);
        fixture.MoveNear(owner, entrance);
        fixture.Houses.QueueAction(owner, entrance, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.RegionId != surface);

        var doorway = fixture.Find(owner, 31, 35, 15317);
        fixture.MoveNear(owner, doorway);
        Assert.IsFalse(fixture.Houses.FindRoomOptions(owner, doorway, BuildRoom).Any(option => option.RoomKey == "TreasureRoom"));
        fixture.BuildRoom(owner, doorway, "Oubliette", 0);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(250000, owner.Inventory.Items.GetCountById(995));

        doorway = fixture.Find(owner, 39, 35, 15317);
        fixture.MoveNear(owner, doorway);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 75);
        var treasure = fixture.Houses.FindRoomOptions(owner, doorway, BuildRoom).Single(option => option.RoomKey == "TreasureRoom");
        Assert.AreEqual((5, 4, -1, 1), (treasure.X, treasure.Y, treasure.Floor, treasure.Rotation));
        fixture.Houses.QueueRoomAction(owner, doorway, BuildRoom, treasure);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(995));

        var basement = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        var treasureObjects = basement.GetRegionPartByLocalPart(5, 4, 0);
        var lighting = treasureObjects.FindAllGameObjects().First(obj => obj.Id == 15330);
        fixture.MoveNear(owner, lighting);
        fixture.Give(owner, 8778, 4);
        fixture.Give(owner, 33, 4);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.QueueFurnitureAction(owner, lighting, BuildFurniture, 8128);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        Assert.HasCount(4, treasureObjects.FindAllGameObjects().Where(obj => obj.Id == 15330));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(4, treasureObjects.FindAllGameObjects().Where(obj => obj.Id == 13342));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(33));

        var stairs = fixture.Find(owner, 27, 35, 13497);
        fixture.MoveNear(owner, stairs);
        fixture.Houses.QueueAction(owner, stairs, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.RegionId == surface);
        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        var removable = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom);
        Assert.IsTrue(removable.Any(option => option.RoomKey == "TreasureRoom"));
        Assert.IsFalse(removable.Any(option => option.RoomKey == "Oubliette"));
    }

    [TestMethod]
    public async Task PortalChamber_DirectionCommitsOnceAndSurvivesAFrameReplacement()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = StarterPlan with
        {
            Rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "PortalChamber", 0,
                [new("Focus", "TeleportFocus"), new("PortalWest", "TeakPortal"), new("PortalEast", "TeakPortal")]))
        };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        owner.Magic.CheckMagicLevel(25).Returns(true);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 65);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8782, 3);
        fixture.Give(owner, 563, 100);
        fixture.Give(owner, 554, 100);
        fixture.Give(owner, 556, 299);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var focus = fixture.Find(owner, 27, 35, 13640);
        fixture.MoveNear(owner, focus);
        var frames = fixture.Houses.FindPortalFrames(owner, focus);
        Assert.HasCount(2, frames);
        var frame = frames.Single(option => option.HotspotKey == "PortalWest").Frame;
        fixture.Houses.QueuePortalDirection(owner, focus, frame, "Varrock");
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(100, owner.Inventory.Items.GetCountById(563));
        Assert.AreEqual(100, owner.Inventory.Items.GetCountById(554));

        fixture.Give(owner, 556, 1);
        fixture.Houses.QueuePortalDirection(owner, focus, frame, "Varrock");
        fixture.Houses.QueuePortalDirection(owner, focus, frame, "Varrock");
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreSame(frame, fixture.Find(owner, 24, 35, 13636));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        foreach (var rune in new[] { 563, 554, 556 })
            Assert.AreEqual(0, owner.Inventory.Items.GetCountById(rune));
        Assert.AreEqual(175d, owner.Statistics.GetSkillExperience(StatisticsConstants.Magic));

        var directed = fixture.Find(owner, 24, 35, 13615);
        fixture.MoveNear(owner, directed);
        Assert.AreEqual(3213, fixture.Houses.FindPortalArrival(owner, directed)?.CoordX);
        Assert.AreEqual(13636, fixture.Find(owner, 31, 35, 13636).Id);
        fixture.Houses.QueueAction(owner, directed, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var marker = fixture.Find(owner, 24, 35, 15406);
        fixture.MoveNear(owner, marker);
        fixture.QueueFurnitureAction(owner, marker, BuildFurniture, 8329);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(3428, fixture.Houses.FindPortalArrival(owner, fixture.Find(owner, 24, 35, 13622))?.CoordY);
        Assert.AreEqual(175d, owner.Statistics.GetSkillExperience(StatisticsConstants.Magic));
    }

    [TestMethod]
    [DataRow(0, true)]
    [DataRow(1, false)]
    [DataRow(2, false)]
    [DataRow(3, false)]
    public async Task Study_TelescopeFacesTheRotatedEdge(int rotation, bool blocked)
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = StarterPlan with
        {
            Rooms = StarterPlan.Rooms.AddRange(new HouseRoomPlacement[]
            {
                new(new(3, 4, 0), "Study", 0, []),
                new(new(4, 4, 0), "Study", 0, []),
                new(new(4, 3, 0), "Study", (byte)rotation, [new("Telescope", "WoodenTelescope")])
            })
        };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var telescope = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!
            .GetRegionPartByLocalPart(4, 3, 0).FindAllGameObjects().Single(obj => obj.Id == 13656);
        fixture.MoveNear(owner, telescope);
        Assert.AreEqual(blocked, fixture.Houses.IsTelescopeBlocked(owner, telescope));
        Assert.IsNull(fixture.Houses.IsTelescopeBlocked(owner, fixture.Portal));
    }

    [TestMethod]
    public async Task Study_FurnishingsStayInTheirOwnRoomAfterDimensionCleanup()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = StarterPlan with
        {
            Rooms = StarterPlan.Rooms.AddRange(new HouseRoomPlacement[]
            {
                new(new(3, 4, 0), "Study", 0, []),
                new(new(4, 3, 0), "Study", 2, [])
            })
        };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        var startingXp = StatisticsHelpers.ExperienceForLevel(44);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, startingXp);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 44);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8778, 5);
        fixture.Give(owner, 1775, 1);
        fixture.Give(owner, 8510, 1);
        fixture.Give(owner, 8780, 3);
        fixture.Give(owner, 567, 1);
        fixture.Give(owner, 8790, 2);
        await fixture.Cleanup.StartAsync(CancellationToken.None);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        IGameObject[] StudyObjects(int x, int y, int id) => fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!
            .GetRegionPartByLocalPart(x, y, 0).FindAllGameObjects().Where(obj => obj.Id == id).ToArray();

        var globe = StudyObjects(4, 3, 15421).Single();
        fixture.MoveNear(owner, globe);
        fixture.QueueFurnitureAction(owner, globe, BuildFurniture, 8341);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var bookcase = StudyObjects(4, 3, 15425).First();
        fixture.MoveNear(owner, bookcase);
        fixture.QueueInstallFlatpack(owner, bookcase, 8510);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(2, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8510));
        var crystal = StudyObjects(4, 3, 15422).Single();
        fixture.MoveNear(owner, crystal);
        fixture.QueueFurnitureAction(owner, crystal, BuildFurniture, 8351);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8780));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(567));
        var chart = StudyObjects(4, 3, 15423).First();
        fixture.MoveNear(owner, chart);
        fixture.QueueFurnitureAction(owner, chart, BuildFurniture, 8354);
        await fixture.TickUntil(() => fixture.Saves.Count == 4);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8790));
        Assert.AreEqual(startingXp + 490, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var telescope = StudyObjects(4, 3, 15424).Single();
        fixture.MoveNear(owner, telescope);
        fixture.QueueFurnitureAction(owner, telescope, BuildFurniture, 8348);
        await fixture.TickUntil(() => fixture.Saves.Count == 5);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(1775));
        Assert.AreEqual(startingXp + 611, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var oldDimension = owner.Location.Dimension;
        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Cleanup.ProcessRegionsIfDue(new Dictionary<int, ICharacter> { [owner.Index] = owner });
        Assert.IsFalse(fixture.Maps.FindAllDimensions().Any(dimension => dimension.Id == oldDimension));

        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var rebuilt = StudyObjects(4, 3, 13649).Single();
        Assert.AreEqual((globe.Location.RegionLocalX, globe.Location.RegionLocalY, globe.Rotation),
            (rebuilt.Location.RegionLocalX, rebuilt.Location.RegionLocalY, rebuilt.Rotation));
        Assert.HasCount(2, StudyObjects(4, 3, 13597));
        Assert.HasCount(1, StudyObjects(4, 3, 13659));
        Assert.HasCount(1, StudyObjects(3, 4, 15421));
        Assert.HasCount(2, StudyObjects(3, 4, 15425));
        Assert.HasCount(1, StudyObjects(3, 4, 15422));
        Assert.HasCount(4, StudyObjects(4, 3, 13662));
        Assert.HasCount(4, StudyObjects(3, 4, 15423));
        Assert.HasCount(1, StudyObjects(4, 3, 13656));
        Assert.HasCount(1, StudyObjects(3, 4, 15424));
        await fixture.Cleanup.StopAsync(CancellationToken.None);
    }

    [TestMethod]
    public async Task ThroneRoom_BuildsThronesSeatingAndFloorDecorationIndependently()
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var plan = StarterPlan with { Rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "ThroneRoom", 0, [])) };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        var startingXp = StatisticsHelpers.ExperienceForLevel(61);
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, startingXp);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 61);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8778, 5);
        fixture.Give(owner, 8786, 1);
        fixture.Give(owner, 8570, 1);
        fixture.Give(owner, 8782, 5);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var room = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!.GetRegionPartByLocalPart(3, 4, 0);
        var throne = fixture.Find(owner, 28, 38, 15426);
        fixture.MoveNear(owner, throne);
        fixture.QueueFurnitureAction(owner, throne, BuildFurniture, 8357);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(2, room.FindAllGameObjects().Where(obj => obj.Id == 13665));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8786));
        Assert.AreEqual(startingXp + 800, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var west = fixture.Find(owner, 24, 35, 15436);
        fixture.MoveNear(owner, west);
        CollectionAssert.AreEqual(new[] { 8112 }, fixture.FindFurnitureProducts(owner, west, BuildFurniture).ToArray());
        fixture.QueueInstallFlatpack(owner, west, 8570);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(6, room.FindAllGameObjects().Where(obj => obj.Id == 13694 && obj.Rotation == 3));
        Assert.HasCount(6, room.FindAllGameObjects().Where(obj => obj.Id == 15437));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8570));
        Assert.AreEqual(startingXp + 800, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        throne = fixture.Find(owner, 27, 38, 13665);
        fixture.MoveNear(owner, throne);
        fixture.Houses.QueueAction(owner, throne, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(2, room.FindAllGameObjects().Where(obj => obj.Id == 15426));
        Assert.HasCount(6, room.FindAllGameObjects().Where(obj => obj.Id == 13694));

        var floor = fixture.Find(owner, 28, 36, 15427);
        fixture.MoveNear(owner, floor);
        fixture.QueueFurnitureAction(owner, floor, BuildFurniture, 8370);
        await fixture.TickUntil(() => fixture.Saves.Count == 4);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(4, room.FindAllGameObjects().Where(obj => obj.Id == 13686));
        Assert.IsEmpty(room.FindAllGameObjects().Where(obj => obj.Id == 15427));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8782));
        Assert.AreEqual(startingXp + 1500, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public async Task ThroneTrapdoor_ConnectsToAnOublietteAndReturnsToTheThroneRoom(bool existingOubliette, bool buildFromBasement)
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "ThroneRoom", 0, []));
        if (existingOubliette || buildFromBasement)
        {
            rooms = rooms.AddRange(new HouseRoomPlacement[]
            {
                new(new(4, 3, 0), "Garden", 2, [new("Centrepiece", "GardenDungeonEntrance")]),
                new(new(4, 3, -1), "DungeonStairs", 2, [new("StairsOrRug", "OakStaircase")]),
                new(new(4, 4, -1), "DungeonJunction", 0, [])
            });
        }
        if (existingOubliette)
            rooms = rooms.Add(new(new(3, 4, -1), "Oubliette", 0, []));

        var owner = fixture.AddPlayer(player, 1, 150000, StarterPlan with { Rooms = rooms });
        owner.Statistics.SetSkillExperience(StatisticsConstants.Construction, StatisticsHelpers.ExperienceForLevel(70));
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 70);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8778, 5);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var marker = fixture.Find(owner, 25, 38, 15438);
        fixture.MoveNear(owner, marker);
        fixture.QueueFurnitureAction(owner, marker, BuildFurniture, 8367);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var trapdoor = (Hagalaz.Services.GameWorld.Model.Maps.GameObjects.GameObject)fixture.Find(owner, 25, 38, 13675);
        fixture.MoveNear(owner, trapdoor);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, trapdoor, ClimbStairs));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));

        trapdoor.Id = 13678;
        var groundRegion = owner.Location.RegionId;
        if (buildFromBasement)
        {
            var entrance = fixture.Find(owner, 36, 28, 13409);
            fixture.MoveNear(owner, entrance);
            fixture.Houses.QueueAction(owner, entrance, ClimbStairs);
            await fixture.TickUntil(() => owner.Location.RegionId != groundRegion);

            var doorway = fixture.Find(owner, 32, 35, 15317);
            fixture.MoveNear(owner, doorway);
            fixture.BuildRoom(owner, doorway, "Oubliette", 0);
        }
        else if (!existingOubliette)
        {
            var option = fixture.Houses.FindRoomOptions(owner, trapdoor, BuildRoom).Single();
            Assert.AreEqual(("Oubliette", 3, 4, -1, 0), (option.RoomKey, option.X, option.Y, option.Floor, option.Rotation));
            fixture.Houses.QueueRoomAction(owner, trapdoor, BuildRoom, option);
        }
        if (!existingOubliette)
        {
            await fixture.TickUntil(() => fixture.Saves.Count == 2);
            fixture.Acknowledge();
            await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        }

        Assert.AreEqual(existingOubliette ? 150000 : 0, owner.Inventory.Items.GetCountById(995));
        if (buildFromBasement)
        {
            var returnLadder = fixture.Find(owner, 25, 38, 13328);
            fixture.MoveNear(owner, returnLadder);
            fixture.Houses.QueueAction(owner, returnLadder, ClimbStairs);
            await fixture.TickUntil(() => owner.Location.RegionId == groundRegion);
        }

        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, trapdoor, RemoveFurniture));
        fixture.Houses.QueueAction(owner, trapdoor, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.RegionId != groundRegion);

        var ladder = fixture.Find(owner, 25, 38, 13328);
        trapdoor.Id = 13675;
        fixture.Houses.QueueAction(owner, ladder, ClimbStairs);
        await fixture.TickUntil(() => owner.Location.RegionId == groundRegion);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, trapdoor, ClimbStairs));
    }

    [TestMethod]
    public async Task GardenSupportingDungeonStairs_StaysInPlaceWhenTheDungeonHasASecondEntrance()
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var stairs = new HouseFurnishing("StairsOrRug", "OakStaircase");
        var plan = StarterPlan with
        {
            Rooms =
            [
                .. StarterPlan.Rooms,
                new(new(4, 3, 0), "Garden", 2, [new("Centrepiece", "GardenDungeonEntrance")]),
                new(new(3, 4, 0), "FormalGarden", 0, [new("Centrepiece", "FormalGardenDungeonEntrance")]),
                new(new(4, 3, -1), "DungeonStairs", 2, [stairs]),
                new(new(3, 4, -1), "DungeonStairs", 0, [stairs]),
                new(new(4, 4, -1), "DungeonJunction", 0, [])
            ]
        };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var exit = fixture.Find(owner, 27, 27, 13405);
        var options = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom);
        Assert.IsFalse(options.Any(option => option.RoomKey == "Garden"));
        var remove = options.Single(option => option is { X: 4, Y: 3, Floor: -1 });
        fixture.Houses.QueueRoomAction(owner, exit, RemoveRoom, remove);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        options = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom);
        Assert.IsTrue(options.Any(option => option.RoomKey == "Garden"));
        Assert.IsFalse(options.Any(option => option.RoomKey == "FormalGarden"));
    }

    [TestMethod]
    public async Task FormalGarden_FlowerSetUsesOneBagAndOneWaterCharge()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = StarterPlan with { Rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "FormalGarden", 0, [])) };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 66);
        fixture.Give(owner, 8457, 1);
        fixture.Give(owner, 5334, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var marker = fixture.Find(owner, 25, 37, 15375);
        fixture.MoveNear(owner, marker);
        fixture.QueueFurnitureAction(owner, marker, BuildFurniture, 8213);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        Assert.HasCount(4, region.FindAllGameObjects().Where(obj => obj.Id == 13446));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8457));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(5333));
        Assert.AreEqual(70d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.AreEqual(70d, owner.Statistics.GetSkillExperience(StatisticsConstants.Farming));
    }

    [TestMethod]
    public async Task Chapel_RunnerBuildsAndRemovesAllPiecesFromOneHotspot()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = ParlourPlan with { Rooms = ParlourPlan.Rooms.Add(new(new(3, 4, 0), "Chapel", 0, [])) };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 45);
        fixture.Give(owner, 8790, 2);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var marker = fixture.Find(owner, 27, 33, 15273);
        fixture.MoveNear(owner, marker);
        var recipe = fixture.Houses.FindFurnitureChoices(owner, marker, BuildFurniture).Single();
        Assert.AreEqual(8316, recipe.PreviewItemId);
        fixture.Houses.QueueFurnitureChoice(owner, marker, BuildFurniture, recipe.Key);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        Assert.HasCount(6, region.FindAllGameObjects().Where(obj => obj.Id == 13589));
        Assert.HasCount(4, region.FindAllGameObjects().Where(obj => obj.Id == 13588));
        Assert.HasCount(16, region.FindAllGameObjects().Where(obj => obj.Id is 15413 or 15414 or 15415));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8790));
        Assert.AreEqual(30d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var corner = fixture.Find(owner, 27, 36, 13588);
        fixture.MoveNear(owner, corner);
        fixture.Houses.QueueAction(owner, corner, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(10, region.FindAllGameObjects().Where(obj => obj.Id is 15273 or 15274));
        Assert.AreEqual(30d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
    }

    [TestMethod]
    public async Task Chapel_OfferingBonusTracksTheTwoBurnersAndRequiresTheInstalledAltar()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var chapel = new HouseRoomPlacement(new(3, 4, 0), "Chapel", 0,
            [new("Altar", "ChapelGildedAltar"), new("Lamps", "ChapelOakBurners")]);
        var plan = ParlourPlan with { Rooms = ParlourPlan.Rooms.Add(chapel) };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var altar = fixture.Find(owner, 27, 37, 13197);
        var left = (GameObject)fixture.Find(owner, 25, 37, 13208);
        var right = (GameObject)fixture.Find(owner, 30, 37, 13208);
        fixture.MoveNear(owner, altar);

        Assert.AreEqual(2.5, fixture.Houses.FindChapelOfferingMultiplier(owner, altar));
        left.Id = 13209;
        Assert.AreEqual(3, fixture.Houses.FindChapelOfferingMultiplier(owner, altar));
        right.Id = 13209;
        Assert.AreEqual(3.5, fixture.Houses.FindChapelOfferingMultiplier(owner, altar));
        left.Id = 13208;
        Assert.AreEqual(3, fixture.Houses.FindChapelOfferingMultiplier(owner, altar));

        fixture.Houses.QueueAction(owner, altar, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, fixture.Houses.FindChapelOfferingMultiplier(owner, altar));
    }

    [TestMethod]
    public async Task Workshop_ToolStoreUpgradeAddsASecondRackAndRemembersBothAfterReentry()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = StarterPlan with { Rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "Workshop", 0, [])) };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 25);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8778, 4);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var marker = fixture.Find(owner, 25, 32, 15443);
        fixture.MoveNear(owner, marker);
        CollectionAssert.AreEqual(new[] { 8384 }, fixture.FindFurnitureProducts(owner, marker, BuildFurniture).ToArray());
        fixture.QueueFurnitureAction(owner, marker, BuildFurniture, 8384);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var firstRack = fixture.Find(owner, 25, 32, 13699);
        fixture.MoveNear(owner, firstRack);
        fixture.QueueFurnitureAction(owner, firstRack, UpgradeFurniture, 8385);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(240d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        fixture.MoveNear(owner, fixture.Find(owner, 27, 27, 13405));
        fixture.Houses.QueueAction(owner, fixture.Find(owner, 27, 27, 13405), Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var rack = fixture.Find(owner, 30, 32, 13700);
        fixture.MoveNear(owner, rack);
        var installed = fixture.Houses.FindInstalledFurniture(owner, rack);
        Assert.IsNotNull(installed);
        Assert.AreEqual("ToolStore2", installed.Key.Value);
        Assert.AreEqual(13699, fixture.Find(owner, 25, 32, 13699).Id);

        fixture.Houses.QueueAction(owner, rack, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        Assert.HasCount(5, region.FindAllGameObjects().Where(obj => obj.Id is >= 15443 and <= 15447));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));
    }

    [TestMethod]
    public async Task CostumeRoom_RejectsSecondBuildAndAcceptsHighLevelFlatpack()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 100000, StarterPlan);
        owner.Statistics.AddExperience(StatisticsConstants.Construction, StatisticsHelpers.ExperienceForLevel(42));
        fixture.Give(owner, 9848, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var east = fixture.Find(owner, 31, 27, 15313);
        fixture.MoveNear(owner, east);
        var stale = fixture.Houses.FindRoomOptions(owner, east, BuildRoom).Single(option => option.RoomKey == "CostumeRoom");
        var north = fixture.Find(owner, 27, 31, 15314);
        fixture.MoveNear(owner, north);
        fixture.BuildRoom(owner, north, "CostumeRoom", 0);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        fixture.MoveNear(owner, east);
        var options = fixture.Houses.FindRoomOptions(owner, east, BuildRoom);
        Assert.IsTrue(options.Any(option => option.RoomKey == "Parlour"));
        Assert.IsFalse(options.Any(option => option.RoomKey == "CostumeRoom"));
        fixture.Houses.QueueRoomAction(owner, east, BuildRoom, stale);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(50000, owner.Inventory.Items.GetCountById(995));
        Assert.HasCount(1, fixture.Saves);

        var space = fixture.Find(owner, 30, 38, 18810);
        fixture.MoveNear(owner, space);
        Assert.IsEmpty(fixture.FindFurnitureProducts(owner, space, BuildFurniture));
        fixture.QueueInstallFlatpack(owner, space, 9848);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(9848));
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, fixture.Find(owner, 30, 38, 18771), RemoveFurniture));
    }

    [TestMethod]
    public async Task CostumeRoom_StoresPersistsAndWithdrawsCapeAndProtectsNonEmptyRemoval()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = StarterPlan with
        {
            Rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "CostumeRoom", 0, [new HouseFurnishing("CapeRack", "MagicalCapeRack")]))
        };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        fixture.GiveEquipment(owner, 1052, EquipmentSlot.Cape);
        fixture.Give(owner, 960, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var rack = fixture.Find(owner, 30, 38, 18771);
        fixture.MoveNear(owner, rack);
        fixture.Houses.QueueStoreCostumeItem(owner, rack, 960);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(960));
        Assert.IsEmpty(fixture.Houses.FindStoredCostumeItems(owner, rack));

        fixture.Houses.QueueStoreCostumeItem(owner, rack, 1052);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(1052));
        CollectionAssert.AreEqual(new[] { 1052 }, fixture.Houses.FindStoredCostumeItems(owner, rack).ToArray());
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, rack, RemoveFurniture));
        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        Assert.IsFalse(fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Any(option => option.RoomKey == "CostumeRoom"));

        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var reopenedRack = fixture.Find(owner, 30, 38, 18771);
        fixture.MoveNear(owner, reopenedRack);
        CollectionAssert.AreEqual(new[] { 1052 }, fixture.Houses.FindStoredCostumeItems(owner, reopenedRack).ToArray());
        fixture.Houses.QueueWithdrawCostumeItem(owner, reopenedRack, 1052);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(1052));
        Assert.IsEmpty(fixture.Houses.FindStoredCostumeItems(owner, reopenedRack));
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, reopenedRack, RemoveFurniture));
    }

    [TestMethod]
    [DataRow(27, 35, 15260, 8588, 13154)]
    [DataRow(30, 39, 15261, 8622, 13161)]
    [DataRow(24, 39, 15262, 8608, 13168)]
    public async Task Bedroom_FlatpackInstallsAndPersistsAcrossReentry(int x, int y, int marker, int flatpack, int placed)
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = StarterPlan with { Rooms = StarterPlan.Rooms.Add(new(new(3, 4, 0), "Bedroom", 0, [])) };
        var owner = fixture.AddPlayer(player, 1, 0, plan);
        fixture.Give(owner, flatpack, 1);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var space = fixture.Find(owner, x, y, marker);
        fixture.MoveNear(owner, space);
        CollectionAssert.AreEqual(new[] { flatpack }, fixture.FindFurnitureProducts(owner, space, InstallFlatpack).ToArray());
        fixture.QueueInstallFlatpack(owner, space, flatpack);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(flatpack));
        Assert.AreEqual(0d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
        Assert.AreEqual(placed, fixture.Find(owner, x, y, placed).Id);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var furniture = fixture.Find(owner, x, y, placed);
        fixture.MoveNear(owner, furniture);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, furniture, RemoveFurniture));
    }

    [TestMethod]
    public async Task Kitchen_BuildsFirepitAndInstallsOnlyTheCompatibleInventoryFlatpack()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseTestData.StarterPlan);
        var houseOwner = (IPlayerOwnedHouseOwner)owner;
        var plan = houseOwner.HousePlan!;
        houseOwner.HousePlan = plan with
        {
            Rooms = plan.Rooms
                .Add(new HouseRoomPlacement(new HouseRoomPosition(3, 4, 0), "Kitchen", 0, []))
                .Add(new HouseRoomPlacement(new HouseRoomPosition(4, 3, 0), "Workshop", 1, [new HouseFurnishing("Workbench", "WorkbenchWithLathe")]))
        };
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 32);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 2353, 1);
        fixture.Give(owner, 1761, 1);
        fixture.Give(owner, 8247, 1);
        fixture.Give(owner, 8778, 3);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        var bench = region.GetRegionPartByLocalPart(4, 3, 0).FindAllGameObjects().Single(obj => obj.Id == 13708);
        fixture.MoveNear(owner, bench);
        fixture.QueueFurnitureAction(owner, bench, MakeFlatpack, 8247);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(8530));
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 5);

        var stove = fixture.Find(owner, 27, 39, 15398);
        fixture.MoveNear(owner, stove);
        CollectionAssert.AreEqual(new[] { 8216 }, fixture.FindFurnitureProducts(owner, stove, BuildFurniture).ToArray());
        fixture.QueueFurnitureAction(owner, stove, BuildFurniture, 8216);
        fixture.QueueInstallFlatpack(owner, stove, 8530);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(2353));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(8530));

        fixture.Give(owner, 1761, 1);
        fixture.QueueFurnitureAction(owner, stove, BuildFurniture, 8216);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(2353));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(1761));
        Assert.AreEqual(13528, fixture.Find(owner, 27, 39, 13528).Id);

        var table = fixture.Find(owner, 27, 35, 15405);
        fixture.MoveNear(owner, table);
        fixture.QueueInstallFlatpack(owner, table, 8247);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(2, fixture.Saves);
        fixture.QueueInstallFlatpack(owner, table, 8530);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8530));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(8247));
        Assert.AreEqual(220d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        Assert.AreEqual(13528, fixture.Find(owner, 27, 39, 13528).Id);
        Assert.AreEqual(13578, fixture.Find(owner, 27, 35, 13578).Id);
    }

    [TestMethod]
    public async Task Kitchen_ShelfPiecesShareOneRecipeAndRestoreTheirMarkersAfterReentry()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseTestData.StarterPlan);
        var houseOwner = (IPlayerOwnedHouseOwner)owner;
        var plan = houseOwner.HousePlan!;
        houseOwner.HousePlan = plan with
        {
            Rooms = plan.Rooms.Add(new HouseRoomPlacement(new HouseRoomPosition(3, 4, 0), "Kitchen", 0, []))
        };
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 67);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8780, 3);
        fixture.Give(owner, 1761, 6);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var utensilSpace = fixture.Find(owner, 31, 38, 15399);
        fixture.MoveNear(owner, utensilSpace);
        CollectionAssert.AreEqual(new[] { 8229 }, fixture.FindFurnitureProducts(owner, utensilSpace, BuildFurniture).ToArray());
        var shelf = fixture.Find(owner, 25, 39, 15400);
        fixture.MoveNear(owner, shelf);
        CollectionAssert.AreEqual(new[] { 8229 }, fixture.FindFurnitureProducts(owner, shelf, BuildFurniture).ToArray());
        fixture.Give(owner, 8784, 2);
        fixture.QueueFurnitureAction(owner, shelf, BuildFurniture, 8229);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreSame(shelf, fixture.Find(owner, 25, 39, 15400));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8784));
        Assert.AreEqual(13551, fixture.Find(owner, 31, 38, 13551).Id);
        Assert.AreEqual(13558, fixture.Find(owner, 30, 39, 13558).Id);
        Assert.AreEqual(13558, fixture.Find(owner, 25, 39, 13558).Id);
        Assert.AreEqual("TeakShelves2", houseOwner.HousePlan!.Rooms.Single(room => room.RoomKey == "Kitchen").Furnishings.Single().RecipeKey);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var shelfPiece = fixture.Find(owner, 25, 39, 13558);
        fixture.MoveNear(owner, shelfPiece);
        Assert.AreEqual(new ConstructionFurnitureKey("TeakShelves2"), fixture.Houses.FindInstalledFurniture(owner, shelfPiece)?.Key);
        fixture.Houses.QueueAction(owner, shelfPiece, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(15399, fixture.Find(owner, 31, 38, 15399).Id);
        Assert.AreEqual(15400, fixture.Find(owner, 25, 39, 15400).Id);
        Assert.AreEqual(15400, fixture.Find(owner, 30, 39, 15400).Id);
        Assert.IsNull(fixture.Houses.FindInstalledFurniture(owner, shelfPiece));
    }

    [TestMethod]
    public async Task DiningRoom_BuildsWithFourIngredientsAndRestoresIndependentRotatedBenches()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseTestData.StarterPlan);
        var houseOwner = (IPlayerOwnedHouseOwner)owner;
        var plan = houseOwner.HousePlan!;
        houseOwner.HousePlan = plan with
        {
            Rooms = plan.Rooms.Add(new HouseRoomPlacement(new HouseRoomPosition(4, 3, 0), "DiningRoom", 2, []))
        };
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 72);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8782, 6);
        fixture.Give(owner, 8790, 4);
        fixture.Give(owner, 8784, 4);
        fixture.Give(owner, 8786, 1);
        fixture.Give(owner, 8562, 2);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        IGameObject[] DiningObjects(int id) => fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!
            .GetRegionPartByLocalPart(4, 3, 0).FindAllGameObjects().Where(obj => obj.Id == id).ToArray();

        var table = DiningObjects(15298).Single();
        fixture.MoveNear(owner, table);
        fixture.QueueFurnitureAction(owner, table, BuildFurniture, 8121);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(6, owner.Inventory.Items.GetCountById(8782));
        Assert.AreEqual(4, owner.Inventory.Items.GetCountById(8790));
        Assert.AreEqual(4, owner.Inventory.Items.GetCountById(8784));

        fixture.Give(owner, 8786, 1);
        fixture.QueueFurnitureAction(owner, table, BuildFurniture, 8121);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8786));
        Assert.HasCount(1, DiningObjects(13299));

        var north = DiningObjects(15299);
        var south = DiningObjects(15300);
        Assert.HasCount(4, north);
        Assert.HasCount(4, south);
        fixture.MoveNear(owner, north[2]);
        fixture.QueueInstallFlatpack(owner, north[2], 8562);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(4, DiningObjects(13300));
        Assert.HasCount(4, DiningObjects(15300));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(8562));

        fixture.MoveNear(owner, south[3]);
        fixture.QueueInstallFlatpack(owner, south[3], 8562);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(8, DiningObjects(13300));

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        Assert.HasCount(1, DiningObjects(13299));
        var rebuilt = DiningObjects(13300);
        Assert.HasCount(8, rebuilt);
        var seat = rebuilt.First(piece => piece.Location.X == north[0].Location.X && piece.Location.Y == north[0].Location.Y);
        fixture.MoveNear(owner, seat);
        fixture.Houses.QueueAction(owner, seat, RemoveFurniture);
        await fixture.TickUntil(() => fixture.Saves.Count == 4);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(4, DiningObjects(13300));
        Assert.HasCount(4, DiningObjects(15299));
        Assert.IsEmpty(DiningObjects(15300));
        Assert.AreEqual(3100d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
    }

}
