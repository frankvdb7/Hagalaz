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

public sealed class PlayerOwnedHouseFurnitureTests
{
    [TestMethod]
    public async Task Building_RejectsPartialCostAndProjectsCommittedChairChangesOnce()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var character = fixture.AddPlayer(player, 1, 1000, PlayerOwnedHousePlan.Starter);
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
        fixture.Houses.QueueFurnitureAction(character, hotspot, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual((2, 2), (character.Inventory.Items.GetCountById(960), character.Inventory.Items.GetCountById(1539)));
        Assert.IsTrue(character.Inventory.TryRemoveItemExact(player.Builder.Create().WithId(1539).WithCount(1).Build()));
        fixture.Give(character, 8794, 1);
        fixture.Houses.QueueFurnitureAction(character, hotspot, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual((2, 1), (character.Inventory.Items.GetCountById(960), character.Inventory.Items.GetCountById(1539)));
        Assert.AreEqual(0d, character.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        CharacterModel? captured = null;
        (double Experience, int Planks, int IronNails, int SteelNails) progressAtSnapshot = default;
        var houseSnapshot = new PlayerOwnedHouseSnapshot(fixture.Houses);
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
        fixture.Houses.QueueFurnitureAction(character, hotspot, BuildFurniture, 8309);
        fixture.Houses.QueueFurnitureAction(character, hotspot, BuildFurniture, 8309);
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
        Assert.IsNull(fixture.Houses.SnapshotReturnTile(character));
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
        var binding = new PlayerOwnedHouseSnapshot(fixture.Houses);
        fixture.Dehydration.Dehydrate(owner).Returns(_ => captured = binding.Dehydrate(owner, new CharacterModel()));

        fixture.Houses.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8309);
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
        CollectionAssert.Contains(fixture.Houses.FindFurnitureProducts(owner, hotspot, BuildFurniture).ToArray(), 8325);
        fixture.Houses.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8325);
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
        fixture.Houses.QueueFurnitureAction(owner, corner, BuildFurniture, 8316);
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
        fixture.Houses.QueueInstallFlatpack(owner, bookcaseSpace, 8510);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(2, Objects(13597));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8510));

        var curtainSpace = Objects(15419)[0];
        fixture.MoveNear(owner, curtainSpace);
        fixture.Houses.QueueFurnitureAction(owner, curtainSpace, BuildFurniture, 8322);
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
        fixture.Houses.QueueFurnitureAction(owner, west, BuildFurniture, 8312);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(2, owner.Inventory.Items.GetCountById(8778));
        Assert.IsEmpty(fixture.Saves);

        fixture.Houses.QueueFurnitureAction(owner, west, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 19);
        var northEast = fixture.Find(owner, 37, 28, 15411);
        fixture.MoveNear(owner, northEast);
        fixture.Houses.QueueFurnitureAction(owner, northEast, BuildFurniture, 8312);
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
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHousePlan.Starter);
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
        CollectionAssert.AreEqual(new[] { 8375, 8377 }, fixture.Houses.FindFurnitureProducts(owner, hotspot, BuildFurniture).ToArray());
        fixture.Houses.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8378);
        fixture.Houses.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8377);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(10, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(3, owner.Inventory.Items.GetCountById(2353));

        fixture.Give(owner, 2353, 3);
        fixture.Houses.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8377);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreSame(hotspot, fixture.Find(owner, 27, 36, 15439));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var steel = fixture.Find(owner, 27, 36, 13706);
        CollectionAssert.AreEqual(new[] { 8378 }, fixture.Houses.FindFurnitureProducts(owner, steel, UpgradeFurniture).ToArray());
        fixture.Houses.QueueFurnitureAction(owner, steel, UpgradeFurniture, 8379);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);

        fixture.Houses.QueueFurnitureAction(owner, steel, UpgradeFurniture, 8378);
        fixture.Houses.QueueFurnitureAction(owner, steel, UpgradeFurniture, 8378);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        Assert.AreSame(steel, fixture.Find(owner, 27, 36, 13706));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var vice = fixture.Find(owner, 27, 36, 13707);
        fixture.Houses.QueueFurnitureAction(owner, vice, UpgradeFurniture, 8379);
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
    [DataRow("WoodenWorkbench", 13704, false)]
    [DataRow("WorkbenchWithLathe", 13708, true)]
    public async Task Flatpacks_RespectBenchTierAndInstallOnlyIntoAnEmptyCompatibleHotspot(string benchKey, int benchId, bool canMakeMahogany)
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, ParlourPlan);
        var houseOwner = (IPlayerOwnedHouseOwner)owner;
        var plan = houseOwner.HousePlan!;
        houseOwner.HousePlan = plan with
        {
            Rooms = plan.Rooms.Add(new HouseRoomPlacement(new HouseRoomPosition(3, 4, 0), "Workshop", 0, [new HouseFurnishing("Workbench", benchKey)]))
        };
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 50);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8778, 4);
        fixture.Give(owner, 8782, 4);
        fixture.Give(owner, 8496, 1);
        fixture.Give(owner, 960, owner.Inventory.Items.FreeSlots);
        Assert.AreEqual(0, owner.Inventory.Items.FreeSlots);
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var bench = fixture.Find(owner, 27, 36, benchId);
        fixture.MoveNear(owner, bench);
        var products = fixture.Houses.FindFurnitureProducts(owner, bench, MakeFlatpack);
        Assert.AreEqual(canMakeMahogany, products.Contains(8315));
        Assert.AreEqual(canMakeMahogany, products.Contains(8247));
        if (!canMakeMahogany)
        {
            fixture.Houses.QueueFurnitureAction(owner, bench, MakeFlatpack, 8315);
            await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
            Assert.AreEqual(4, owner.Inventory.Items.GetCountById(8782));
            Assert.IsEmpty(fixture.Saves);
        }

        var product = canMakeMahogany ? 8315 : 8312;
        var flatpack = canMakeMahogany ? 8508 : 8502;
        fixture.MoveNear(owner, fixture.Find(owner, 27, 27, 13405));
        fixture.Houses.QueueFurnitureAction(owner, bench, MakeFlatpack, product);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        fixture.MoveNear(owner, bench);
        fixture.Houses.QueueFurnitureAction(owner, bench, MakeFlatpack, product);
        fixture.Houses.QueueFurnitureAction(owner, bench, MakeFlatpack, product);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(flatpack));
        var experience = canMakeMahogany ? 280d : 120d;
        Assert.AreEqual(experience, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));

        var chairSpace = fixture.Find(owner, 34, 28, 15410);
        fixture.MoveNear(owner, chairSpace);
        CollectionAssert.Contains(fixture.Houses.FindFurnitureProducts(owner, chairSpace, InstallFlatpack).ToArray(), flatpack);
        fixture.Houses.QueueInstallFlatpack(owner, chairSpace, flatpack);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        chairSpace = fixture.Find(owner, 34, 28, 15410);
        fixture.MoveNear(owner, chairSpace);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 1);
        fixture.Houses.QueueInstallFlatpack(owner, chairSpace, 8375);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);

        fixture.Houses.QueueInstallFlatpack(owner, chairSpace, flatpack);
        fixture.Houses.QueueInstallFlatpack(owner, chairSpace, flatpack);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        Assert.AreSame(chairSpace, fixture.Find(owner, 34, 28, 15410));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var chair = fixture.Find(owner, 34, 28, canMakeMahogany ? 13587 : 13584);
        fixture.Houses.QueueInstallFlatpack(owner, chair, 8496);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(2, fixture.Saves);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(flatpack));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(8496));
        Assert.AreEqual(experience, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
    }

    [TestMethod]
    public async Task Kitchen_BuildsFirepitAndInstallsOnlyTheCompatibleInventoryFlatpack()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHousePlan.Starter);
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
        fixture.Houses.QueueFurnitureAction(owner, bench, MakeFlatpack, 8247);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(8778));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(8530));
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 5);

        var stove = fixture.Find(owner, 27, 39, 15398);
        fixture.MoveNear(owner, stove);
        CollectionAssert.AreEqual(new[] { 8216 }, fixture.Houses.FindFurnitureProducts(owner, stove, BuildFurniture).ToArray());
        fixture.Houses.QueueFurnitureAction(owner, stove, BuildFurniture, 8216);
        fixture.Houses.QueueInstallFlatpack(owner, stove, 8530);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(2353));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(8530));

        fixture.Give(owner, 1761, 1);
        fixture.Houses.QueueFurnitureAction(owner, stove, BuildFurniture, 8216);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(2353));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(1761));
        Assert.AreEqual(13528, fixture.Find(owner, 27, 39, 13528).Id);

        var table = fixture.Find(owner, 27, 35, 15405);
        fixture.MoveNear(owner, table);
        fixture.Houses.QueueInstallFlatpack(owner, table, 8247);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(2, fixture.Saves);
        fixture.Houses.QueueInstallFlatpack(owner, table, 8530);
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
    public async Task Kitchen_ShelfPiecesShareOneRecipeAndBarrelChecksCookingAndEveryIngredient()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHousePlan.Starter);
        var houseOwner = (IPlayerOwnedHouseOwner)owner;
        var plan = houseOwner.HousePlan!;
        houseOwner.HousePlan = plan with
        {
            Rooms = plan.Rooms.Add(new HouseRoomPlacement(new HouseRoomPosition(3, 4, 0), "Kitchen", 0, []))
        };
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 67);
        owner.Statistics.SetSkillLevel(StatisticsConstants.Cooking, 53);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 8780, 3);
        fixture.Give(owner, 1761, 6);
        fixture.Give(owner, 8784, 1);
        fixture.Give(owner, 8778, 3);
        fixture.Give(owner, 5755, 8);
        fixture.Give(owner, 2353, 2);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var barrel = fixture.Find(owner, 24, 38, 15401);
        fixture.MoveNear(owner, barrel);
        fixture.Houses.QueueFurnitureAction(owner, barrel, BuildFurniture, 8244);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(8, owner.Inventory.Items.GetCountById(5755));

        var utensilSpace = fixture.Find(owner, 31, 38, 15399);
        fixture.MoveNear(owner, utensilSpace);
        CollectionAssert.AreEqual(new[] { 8229 }, fixture.Houses.FindFurnitureProducts(owner, utensilSpace, BuildFurniture).ToArray());
        var shelf = fixture.Find(owner, 25, 39, 15400);
        fixture.MoveNear(owner, shelf);
        CollectionAssert.AreEqual(new[] { 8229 }, fixture.Houses.FindFurnitureProducts(owner, shelf, BuildFurniture).ToArray());
        fixture.Houses.QueueFurnitureAction(owner, shelf, BuildFurniture, 8229);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(3, owner.Inventory.Items.GetCountById(8780));
        Assert.AreEqual(6, owner.Inventory.Items.GetCountById(1761));

        fixture.Give(owner, 8784, 1);
        fixture.Houses.QueueFurnitureAction(owner, shelf, BuildFurniture, 8229);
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

        owner.Statistics.SetSkillLevel(StatisticsConstants.Cooking, 54);
        barrel = fixture.Find(owner, 24, 38, 15401);
        fixture.MoveNear(owner, barrel);
        fixture.Houses.QueueFurnitureAction(owner, barrel, BuildFurniture, 8244);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(5755));
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(2353));
        Assert.AreEqual(13573, fixture.Find(owner, 24, 38, 13573).Id);
        Assert.AreEqual(1154d, owner.Statistics.GetSkillExperience(StatisticsConstants.Construction));
    }

    [TestMethod]
    public async Task DiningRoom_BuildsWithFourIngredientsAndRestoresIndependentRotatedBenches()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHousePlan.Starter);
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
        fixture.Houses.QueueFurnitureAction(owner, table, BuildFurniture, 8121);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(6, owner.Inventory.Items.GetCountById(8782));
        Assert.AreEqual(4, owner.Inventory.Items.GetCountById(8790));
        Assert.AreEqual(4, owner.Inventory.Items.GetCountById(8784));

        fixture.Give(owner, 8786, 1);
        fixture.Houses.QueueFurnitureAction(owner, table, BuildFurniture, 8121);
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
        fixture.Houses.QueueInstallFlatpack(owner, north[2], 8562);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(4, DiningObjects(13300));
        Assert.HasCount(4, DiningObjects(15300));
        Assert.AreEqual(1, owner.Inventory.Items.GetCountById(8562));

        fixture.MoveNear(owner, south[3]);
        fixture.Houses.QueueInstallFlatpack(owner, south[3], 8562);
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
