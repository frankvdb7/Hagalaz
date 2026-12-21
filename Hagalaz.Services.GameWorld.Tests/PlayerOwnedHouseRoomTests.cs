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

[TestClass]
public sealed class PlayerOwnedHouseRoomTests
{
    [TestMethod]
    public async Task RemoveRoom_QueriesAndQueuedExecutionRejectNonExitTargets()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = PlayerOwnedHouseTestData.StarterPlan;
        var workshop = new HouseRoomPlacement(new(3, 4, 0), "Workshop", 0, []);
        var owner = fixture.AddPlayer(player, 1, 0, plan with { Rooms = plan.Rooms.Add(workshop) });
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        var validOption = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Single();

        var nonExit = fixture.Find(owner, 31, 27, 15313);
        fixture.MoveNear(owner, nonExit);
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, nonExit, RemoveRoom));
        Assert.IsEmpty(fixture.Houses.FindRoomOptions(owner, nonExit, RemoveRoom));

        fixture.Houses.QueueRoomAction(owner, nonExit, RemoveRoom, validOption);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(2, ((IPlayerOwnedHouseOwner)owner).HousePlan!.Rooms.Length);
    }

    [TestMethod]
    public async Task RemoveRoom_BlocksStaleConstructionUntilAcknowledgedAndStillAllowsLeave()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = PlayerOwnedHouseTestData.StarterPlan;
        var workshop = new HouseRoomPlacement(new(3, 4, 0), "Workshop", 0, [new("Workbench", "SteelFramedWorkbench")]);
        var owner = fixture.AddPlayer(player, 1, 0, plan with { Rooms = plan.Rooms.Add(workshop) });
        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 62);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var bench = fixture.Find(owner, 27, 36, 13706);
        fixture.MoveNear(owner, bench);
        Assert.IsNotEmpty(fixture.Houses.FindFurnitureChoices(owner, bench, UpgradeFurniture));
        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        var remove = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Single();
        fixture.Houses.QueueRoomAction(owner, exit, RemoveRoom, remove);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.HasCount(1, ((IPlayerOwnedHouseOwner)owner).HousePlan!.Rooms);

        fixture.MoveNear(owner, bench);
        Assert.AreSame(bench, fixture.Find(owner, 27, 36, 13706));
        Assert.IsEmpty(fixture.Houses.FindFurnitureChoices(owner, bench, UpgradeFurniture));
        Assert.IsEmpty(fixture.FindFurnitureProducts(owner, bench, UpgradeFurniture));
        fixture.QueueFurnitureAction(owner, bench, UpgradeFurniture, 8378);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 1);

        fixture.MoveNear(owner, exit);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, exit, Leave));
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);

        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);
    }

    [TestMethod]
    public async Task RoomChoices_RotateAndConnectThenRemoveWithoutRefund()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 7000, PlayerOwnedHouseTestData.StarterPlan);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var door = fixture.Find(owner, 27, 31, 15314);
        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        Assert.IsTrue(region.GetCollision(27, 31, 0).HasFlag(CollisionFlag.WallNorth));
        fixture.MoveNear(owner, door);
        Assert.IsFalse(fixture.Houses.FindRoomOptions(owner, door, BuildRoom).Any(option => option.RoomKey == "Kitchen"));
        owner.Statistics.AddExperience(StatisticsConstants.Construction, StatisticsHelpers.ExperienceForLevel(5));
        var offers = fixture.Houses.FindRoomOptions(owner, door, BuildRoom);
        CollectionAssert.AreEquivalent(new[] { 0, 3 }, offers.Where(offer => offer.RoomKey == "Kitchen").Select(offer => offer.Rotation).ToArray());

        fixture.BuildRoom(owner, door, "Kitchen", 3);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreSame(door, fixture.Find(owner, 27, 31, 15314));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(3, region.FindRegionPartByLocalPart(3, 4, 0)!.Rotation);
        Assert.IsFalse(region.GetCollision(27, 31, 0).HasFlag(CollisionFlag.WallNorth));
        Assert.IsFalse(region.GetCollision(27, 32, 0).HasFlag(CollisionFlag.WallSouth));
        Assert.IsFalse(region.FindGameObjects(27, 31, 0).Any(obj => obj.Id == 15314));
        Assert.IsFalse(region.FindGameObjects(27, 32, 0).Any(obj => obj.ShapeType == ShapeType.Wall));

        var staleOffer = offers.Single(offer => offer.RoomKey == "Kitchen" && offer.Rotation == 3);
        fixture.Houses.QueueRoomAction(owner, door, BuildRoom, staleOffer);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.HasCount(1, fixture.Saves);

        var secondDoor = region.FindGameObjects(31, 35, 0).Single(obj => obj.ShapeType == ShapeType.Wall);
        fixture.MoveNear(owner, secondDoor);
        fixture.BuildRoom(owner, secondDoor, "Parlour", 0);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var currentExit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, currentExit);
        var leaf = fixture.Houses.FindRoomOptions(owner, currentExit, RemoveRoom).Single();
        Assert.AreEqual("Parlour", leaf.RoomKey);
        fixture.Houses.QueueRoomAction(owner, currentExit, RemoveRoom, leaf);
        await fixture.TickUntil(() => fixture.Saves.Count == 3);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        var kitchen = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Single(option => option.RoomKey == "Kitchen");
        Assert.AreEqual("Kitchen", kitchen.RoomKey);
        fixture.Houses.QueueRoomAction(owner, exit, RemoveRoom, kitchen);
        await fixture.TickUntil(() => fixture.Saves.Count == 4);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.IsFalse(region.FindRegionPartByLocalPart(3, 4, 0)!.HasDrawSource);
        Assert.IsTrue(region.GetCollision(27, 31, 0).HasFlag(CollisionFlag.WallNorth));
        Assert.AreEqual(15314, fixture.Find(owner, 27, 31, 15314).Id);
        Assert.AreEqual(1000, owner.Inventory.Items.GetCountById(995));
        exit = fixture.Find(owner, 27, 27, 13405);
        Assert.IsEmpty(fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom));
    }

    [TestMethod]
    public async Task RoomChanges_PreserveAnUnchangedLitFireplaceInstance()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var parlour = ParlourPlan.Rooms.Single(room => room.RoomKey == "Parlour");
        var plan = ParlourPlan with
        {
            Rooms = ParlourPlan.Rooms.Replace(parlour,
                parlour with { Furnishings = [new HouseFurnishing("Fireplace", "ClayFireplace")] })
        };
        var owner = fixture.AddPlayer(player, 1, 10000, plan);
        owner.Statistics.AddExperience(StatisticsConstants.Construction, StatisticsHelpers.ExperienceForLevel(5));
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var fireplace = fixture.Find(owner, 35, 31, 13609);
        var objects = new GameObjectService(fixture.Maps, Substitute.For<IGameObjectDefinitionRepository>(),
            Substitute.For<ITypeProvider<GameObjectDefinition>>());
        objects.UpdateGameObject(new GameObjectUpdate { Instance = fireplace, Id = 13610, Rotation = fireplace.Rotation });

        var gardenDoor = fixture.Find(owner, 27, 31, 15314);
        fixture.MoveNear(owner, gardenDoor);
        fixture.BuildRoom(owner, gardenDoor, "Kitchen", 3);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreSame(fireplace, fixture.Find(owner, 35, 31, 13610));

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        var kitchen = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Single(option => option.RoomKey == "Kitchen");
        fixture.Houses.QueueRoomAction(owner, exit, RemoveRoom, kitchen);
        await fixture.TickUntil(() => fixture.Saves.Count == 2);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.AreSame(fireplace, fixture.Find(owner, 35, 31, 13610));
    }

    [TestMethod]
    public async Task AcknowledgementAfterRetirement_DoesNotUpdateAReusedDimension()
    {
        using var fixture = new Fixture();
        using var first = CreatePlayer();
        using var second = CreatePlayer();
        var owner = fixture.AddPlayer(first, 1, 1000, PlayerOwnedHouseTestData.StarterPlan);
        var other = fixture.AddPlayer(second, 2, 0, PlayerOwnedHouseTestData.StarterPlan);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var oldId = owner.Location.Dimension;
        var oldRegion = fixture.Maps.FindMapRegion(owner.Location.RegionId, oldId)!;
        var door = fixture.Find(owner, 31, 27, 15313);
        fixture.MoveNear(owner, door);
        fixture.BuildRoom(owner, door, "Parlour", 0);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);

        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        fixture.Houses.QueueAction(owner, exit, Leave);
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        var dimension = fixture.Maps.FindAllDimensions().Single(value => value.Id == oldId);
        Assert.IsTrue(fixture.Maps.TryRemoveMapRegion(oldRegion.Id, oldId, oldRegion));
        oldRegion.Destroy();
        Assert.IsTrue(fixture.Maps.TryRemoveEmptyDimension(dimension));

        fixture.Houses.QueueAction(other, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => other.Location.Dimension == oldId);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        var replacement = fixture.Maps.FindMapRegion(other.Location.RegionId, oldId)!;
        Assert.IsFalse(replacement.FindRegionPartByLocalPart(4, 3, 0)?.HasDrawSource ?? false);
        fixture.MoveNear(other, door);
        Assert.IsFalse(fixture.Houses.CanPerformAction(other, door, BuildRoom));

        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        Assert.AreEqual(15412, fixture.Find(owner, 36, 27, 15412).Id);
    }

    [TestMethod]
    public async Task Leave_ReclaimsVacatedDimensionsAcrossMoreVisitsThanTheSharedCapacity()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseTestData.StarterPlan);
        await fixture.Cleanup.StartAsync(CancellationToken.None);
        Assert.IsTrue(fixture.Maps.TryCreateDimension(out var otherInstance));
        fixture.Maps.GetOrCreateMapRegion(fixture.Portal.Location.RegionId, otherInstance.Id);
        var characters = new Dictionary<int, ICharacter> { [owner.Index] = owner };
        for (var visit = 0; visit < 260; visit++)
        {
            fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
            await fixture.TickUntil(() => owner.Location.Dimension != 0);
            var oldId = owner.Location.Dimension;
            var exit = fixture.Find(owner, 27, 27, 13405);
            var region = fixture.Maps.FindMapRegion(exit.Location.RegionId, oldId)!;

            fixture.MoveNear(owner, exit);
            fixture.Houses.QueueAction(owner, exit, Leave);
            await fixture.TickUntil(() => owner.Location.Dimension == 0);

            if (visit == 0)
            {
                owner.Viewport.VisibleRegions.Returns([region]);
                fixture.Cleanup.ProcessRegionsIfDue(characters);
                Assert.AreSame(region, fixture.Maps.FindMapRegion(region.Id, oldId));
                owner.Viewport.VisibleRegions.Returns([]);
            }

            fixture.Cleanup.ProcessRegionsIfDue(characters);
            Assert.IsFalse(fixture.Maps.FindAllDimensions().Any(dimension => dimension.Id == oldId));
        }

        Assert.IsTrue(fixture.Maps.TryCreateDimension(out var newInstance));
        Assert.AreNotSame(otherInstance, newInstance);
        Assert.Contains(otherInstance, fixture.Maps.FindAllDimensions());
        await fixture.Cleanup.StopAsync(CancellationToken.None);
    }

    [TestMethod]
    public async Task BuildRoom_MissingTemplateHotspotRejectsThePlanBeforePayment()
    {
        using var fixture = new Fixture(missingHotspot: 15412);
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 1000, PlayerOwnedHouseTestData.StarterPlan);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var door = fixture.Find(owner, 31, 27, 15313);
        fixture.MoveNear(owner, door);

        fixture.BuildRoom(owner, door, "Parlour", 0);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(1000, owner.Inventory.Items.GetCountById(995));
        Assert.AreSame(PlayerOwnedHouseTestData.StarterPlan, ((IPlayerOwnedHouseOwner)owner).HousePlan);
        Assert.IsTrue(fixture.Houses.IsInHouse(owner));
        Assert.AreSame(door, fixture.Find(owner, 31, 27, 15313));
    }

    [TestMethod]
    public async Task BuildFurniture_PostCommitSpawnFailureClosesTheSceneAndAllowsReentry()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, ParlourPlan);
        fixture.Give(owner, 960, 2);
        fixture.Give(owner, 2347, 1);
        fixture.Give(owner, 8794, 1);
        fixture.Give(owner, 1539, 2);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var hotspot = fixture.Find(owner, 36, 27, 15412);
        fixture.MoveNear(owner, hotspot);
        fixture.FailNextSpawnOf = 13581;

        fixture.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.AreEqual(0, owner.Location.Dimension);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(960));
        Assert.IsFalse(fixture.Houses.IsInHouse(owner));
        fixture.Cleanup.ProcessRegionsIfDue(new Dictionary<int, ICharacter> { [owner.Index] = owner });
        Assert.IsNull(fixture.Maps.FindMapRegion(hotspot.Location.RegionId, hotspot.Location.Dimension));
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        Assert.AreEqual(13581, fixture.Find(owner, 36, 27, 13581).Id);
        Assert.HasCount(1, fixture.Saves);
    }

    [TestMethod]
    public async Task UpperFloor_AllowsSupportedIndoorRoomsAndExcludesGardens()
    {
        using var fixture = new Fixture(includeStairs: true);
        using var player = CreatePlayer();
        var stairs = new HouseFurnishing("StairsOrRug", "OakStaircase");
        var plan = PlayerOwnedHouseTestData.StarterPlan with
        {
            Rooms = PlayerOwnedHouseTestData.StarterPlan.Rooms
                .Add(new(new(4, 3, 0), "SkillHall", 0, [stairs]))
                .Add(new(new(4, 3, 1), "SkillHall", 0, [stairs]))
        };
        var owner = fixture.AddPlayer(player, 1, 2000, plan);
        owner.Statistics.AddExperience(StatisticsConstants.Construction, StatisticsHelpers.ExperienceForLevel(60));
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var supportedDoor = fixture.Find(owner, 32, 28, 15307, floor: 1);
        fixture.MoveNear(owner, supportedDoor);
        var supportedOptions = fixture.Houses.FindRoomOptions(owner, supportedDoor, BuildRoom);
        Assert.IsTrue(supportedOptions.Any(option => option.RoomKey == "Parlour" && option.Floor == 1));
        Assert.IsFalse(supportedOptions.Any(option => option.RoomKey is "Garden" or "FormalGarden" or "ThroneRoom"));

        var unsupportedDoor = fixture.Find(owner, 39, 27, 15307, floor: 1);
        fixture.MoveNear(owner, unsupportedDoor);
        Assert.IsEmpty(fixture.Houses.FindRoomOptions(owner, unsupportedDoor, BuildRoom));

        fixture.MoveNear(owner, supportedDoor);
        fixture.BuildRoom(owner, supportedDoor, "Parlour", 2);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(1000, owner.Inventory.Items.GetCountById(995));
        Assert.AreEqual(15412, fixture.Find(owner, 27, 28, 15412, floor: 1).Id);
    }

}
