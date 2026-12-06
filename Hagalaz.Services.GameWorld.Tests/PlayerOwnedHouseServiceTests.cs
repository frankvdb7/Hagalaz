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

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class PlayerOwnedHouseServiceTests
{
    private static Scenario CreatePlayer() => new(Substitute.For<ICharacter, IPlayerOwnedHouseOwner>());

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task HouseSupplies_CannotTransferOrPersistAndExpireWhenLeaving(bool teleport)
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHousePlan.Starter);
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => fixture.Houses.IsInHouse(owner));
        fixture.GiveHouseSupply(owner, 7740);
        fixture.Give(owner, 1917, 1);
        fixture.Give(owner, 1927, 1);
        fixture.Give(owner, 1923, 1);
        var inventory = (InventoryContainer)owner.Inventory;
        var draft = inventory.Items.GetById(7740)!;
        Assert.IsNotNull(draft);
        Assert.IsFalse(inventory.TryTransferItemTo(Substitute.For<IItemContainer>(), draft, 1));
        Assert.IsFalse(inventory.DropItem(draft));
        CollectionAssert.AreEqual(new[] { 1917, 1927, 1923 }, inventory.Dehydrate().Select(item => item.ItemId).ToArray());

        if (teleport)
            owner.Movement.Teleport(Teleport.Create(Location.Create(3200, 3200, 0)));
        else
        {
            var exit = fixture.Find(owner, 27, 27, 13405);
            fixture.MoveNear(owner, exit);
            fixture.Houses.QueueAction(owner, exit, Leave);
        }
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        Assert.IsFalse(fixture.Houses.IsInHouse(owner));
        Assert.AreEqual(0, inventory.Items.GetCountById(7740));
        Assert.AreEqual(1, inventory.Items.GetCountById(1917));
        Assert.AreEqual(1, inventory.Items.GetCountById(1927));
        Assert.AreEqual(1, inventory.Items.GetCountById(1923));
    }

    [TestMethod]
    public void HouseLayout_RoundTripsThroughTheTypedSnapshot()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        using var restored = CreatePlayer();
        var binding = new PlayerOwnedHouseSnapshot(fixture.Houses);
        var plan = ParlourPlan with { Rooms = ParlourPlan.Rooms.SetItem(1, ParlourPlan.Rooms[1] with { Furnishings = [new("ChairEast", "CrudeWoodenChair")] }) };
        var model = new CharacterModel { HousePlan = plan };
        binding.Hydrate(player.Owner, model);
        binding.Hydrate(restored.Owner, binding.Dehydrate(player.Owner, new CharacterModel()));
        Assert.AreEqual(plan, ((IPlayerOwnedHouseOwner)restored.Owner).HousePlan);
    }

    [TestMethod]
    public async Task HouseSnapshot_SavesReturnCoordinatesOnlyDuringAHouseVisit()
    {
        using var fixture = new Fixture();
        using var player = new Scenario(Substitute.For<ICharacter, IPlayerOwnedHouseOwner, IDehydratable<HydratedDetailsDto>>());
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHousePlan.Starter);
        ((IDehydratable<HydratedDetailsDto>)owner).Dehydrate().Returns(_ =>
            new HydratedDetailsDto { CoordX = owner.Location.X, CoordY = owner.Location.Y, CoordZ = owner.Location.Z });
        var details = new DetailsDehydrator();
        var snapshots = new CharacterDehydrationService([details, new PlayerOwnedHouseSnapshot(fixture.Houses)]);
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => fixture.Houses.IsInHouse(owner));

        var privateDetails = details.Dehydrate(owner, new CharacterModel()).Details;
        Assert.AreEqual((owner.Location.X, owner.Location.Y, owner.Location.Z), (privateDetails.CoordX, privateDetails.CoordY, privateDetails.CoordZ));
        var saved = snapshots.Dehydrate(owner).Details;
        Assert.AreEqual((2953, 3224, 0), (saved.CoordX, saved.CoordY, saved.CoordZ));

        owner.Movement.Teleport(Teleport.Create(Location.Create(3200, 3200, 0)));
        await fixture.TickUntil(() => owner.Location.Dimension == 0);
        saved = snapshots.Dehydrate(owner).Details;
        Assert.AreEqual((3200, 3200, 0), (saved.CoordX, saved.CoordY, saved.CoordZ));
    }

    [TestMethod]
    public async Task Purchase_ChargesOnceAndEntryKeepsBothOwnersIsolated()
    {
        using var fixture = new Fixture();
        using var first = CreatePlayer();
        using var second = CreatePlayer();
        var owner = fixture.AddPlayer(first, 1, 2000);
        var other = fixture.AddPlayer(second, 2, 0, PlayerOwnedHousePlan.Starter);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, fixture.Portal, BuyHouse));

        fixture.Houses.QueueAction(owner, fixture.Portal, BuyHouse);
        fixture.Houses.QueueAction(owner, fixture.Portal, BuyHouse);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreEqual(1000, owner.Inventory.Items.GetCountById(995));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        fixture.Houses.QueueAction(other, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0 && other.Location.Dimension != 0);
        Assert.AreNotEqual(owner.Location.Dimension, other.Location.Dimension);
        var ownerExit = fixture.Find(owner, 27, 27, 13405);
        var otherExit = fixture.Find(other, 27, 27, 13405);
        owner.Location.Returns(Location.Create(ownerExit.Location.X - 1, ownerExit.Location.Y, 0, owner.Location.Dimension));
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, ownerExit, Leave));
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, otherExit, Leave));
        var otherDoor = fixture.Find(other, 31, 27, 15313);
        fixture.MoveNear(other, otherDoor);
        Assert.IsFalse(fixture.Houses.CanPerformAction(other, otherDoor, BuildRoom));
        Assert.AreEqual((2953, 3224, 0), (fixture.Houses.SnapshotReturnTile(owner)!.X, fixture.Houses.SnapshotReturnTile(owner)!.Y, fixture.Houses.SnapshotReturnTile(owner)!.Dimension));
    }

    [TestMethod]
    public async Task Purchase_PublishesAfterTheNormalRetryWhenImmediateHandoffFails()
    {
        using var fixture = new Fixture { FailNextSave = true };
        using var player = CreatePlayer();
        var character = fixture.AddPlayer(player, 1, 2000);
        fixture.Houses.QueueAction(character, fixture.Portal, BuyHouse);
        await fixture.TickUntil(() => character.Inventory.Items.GetCountById(995) == 1000);
        Assert.AreEqual(0, fixture.Saves.Count);

        fixture.AcknowledgeNextCapture(character);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(1000, character.Inventory.Items.GetCountById(995));
        Assert.IsTrue(fixture.Houses.CanPerformAction(character, fixture.Portal, Enter));
    }

    [TestMethod]
    [DataRow(Enter)]
    [DataRow(BuyHouse)]
    public async Task PortalAction_StopsBeforeEnteringOrChargingWhenTheCharacterDisconnects(PlayerOwnedHouseAction action)
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var character = fixture.AddPlayer(player, 1, 1000, action == Enter ? PlayerOwnedHousePlan.Starter : PlayerOwnedHousePlan.Unowned);
        var release = new TaskCompletionSource<MapRegionTemplate>(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Loader.LoadAsync(7503, Arg.Any<int[]>(), Arg.Any<CancellationToken>()).Returns(release.Task);
        fixture.Houses.QueueAction(character, fixture.Portal, action);
        fixture.Scheduler.Tick();
        _ = fixture.Loader.Received(1).LoadAsync(7503, Arg.Any<int[]>(), Arg.Any<CancellationToken>());

        Assert.IsTrue(fixture.Logouts.TryBeginLogout(character, out _));
        release.SetResult(Fixture.Template());
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, character.Location.Dimension);
        Assert.AreEqual(1, fixture.Maps.FindAllDimensions().Count);
        Assert.AreEqual(1000, character.Inventory.Items.GetCountById(995));
        Assert.IsEmpty(fixture.Saves);
    }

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

    [TestMethod]
    public async Task RemoveRoom_BlocksStaleConstructionUntilAcknowledgedAndStillAllowsLeave()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var plan = PlayerOwnedHousePlan.Starter;
        var workshop = new HouseRoomPlacement(new(3, 4, 0), "Workshop", 0, [new("Workbench", "SteelFramedWorkbench")]);
        var owner = fixture.AddPlayer(player, 1, 0, plan with { Rooms = plan.Rooms.Add(workshop) });
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var bench = fixture.Find(owner, 27, 36, 13706);
        fixture.MoveNear(owner, bench);
        Assert.IsTrue(fixture.Houses.CanPerformAction(owner, bench, UpgradeFurniture));
        var exit = fixture.Find(owner, 27, 27, 13405);
        fixture.MoveNear(owner, exit);
        var remove = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Single();
        fixture.Houses.QueueRoomAction(owner, exit, RemoveRoom, remove);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.HasCount(1, ((IPlayerOwnedHouseOwner)owner).HousePlan!.Rooms);

        fixture.MoveNear(owner, bench);
        Assert.AreSame(bench, fixture.Find(owner, 27, 36, 13706));
        Assert.IsFalse(fixture.Houses.CanPerformAction(owner, bench, UpgradeFurniture));
        Assert.IsEmpty(fixture.Houses.FindFurnitureProducts(owner, bench, UpgradeFurniture));
        fixture.Houses.QueueFurnitureAction(owner, bench, UpgradeFurniture, 8378);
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
        var owner = fixture.AddPlayer(player, 1, 7000, PlayerOwnedHousePlan.Starter);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);

        var door = fixture.Find(owner, 27, 31, 15314);
        fixture.MoveNear(owner, door);
        var offers = fixture.Houses.FindRoomOptions(owner, door, BuildRoom);
        CollectionAssert.AreEquivalent(new[] { 0, 3 }, offers.Where(offer => offer.RoomKey == "Kitchen").Select(offer => offer.Rotation).ToArray());

        fixture.BuildRoom(owner, door, "Kitchen", 3);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(7000, owner.Inventory.Items.GetCountById(995));
        Assert.IsEmpty(fixture.Saves);

        owner.Statistics.SetSkillLevel(StatisticsConstants.Construction, 5);
        fixture.BuildRoom(owner, door, "Kitchen", 3);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        Assert.AreSame(door, fixture.Find(owner, 27, 31, 15314));
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        var region = fixture.Maps.FindMapRegion(owner.Location.RegionId, owner.Location.Dimension)!;
        Assert.AreEqual(3, region.FindRegionPartByLocalPart(3, 4, 0)!.Rotation);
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
        var kitchen = fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom).Single();
        Assert.AreEqual("Kitchen", kitchen.RoomKey);
        fixture.Houses.QueueRoomAction(owner, exit, RemoveRoom, kitchen);
        await fixture.TickUntil(() => fixture.Saves.Count == 4);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.IsFalse(region.FindRegionPartByLocalPart(3, 4, 0)!.HasDrawSource);
        Assert.AreEqual(15314, fixture.Find(owner, 27, 31, 15314).Id);
        Assert.AreEqual(1000, owner.Inventory.Items.GetCountById(995));
        exit = fixture.Find(owner, 27, 27, 13405);
        Assert.IsEmpty(fixture.Houses.FindRoomOptions(owner, exit, RemoveRoom));
    }

    [TestMethod]
    public async Task AcknowledgementAfterRetirement_DoesNotUpdateAReusedDimension()
    {
        using var fixture = new Fixture();
        using var first = CreatePlayer();
        using var second = CreatePlayer();
        var owner = fixture.AddPlayer(first, 1, 1000, PlayerOwnedHousePlan.Starter);
        var other = fixture.AddPlayer(second, 2, 0, PlayerOwnedHousePlan.Starter);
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
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHousePlan.Starter);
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
                await fixture.Cleanup.ProcessRegionsIfDueAsync(characters);
                Assert.AreSame(region, fixture.Maps.FindMapRegion(region.Id, oldId));
                owner.Viewport.VisibleRegions.Returns([]);
            }

            await fixture.Cleanup.ProcessRegionsIfDueAsync(characters);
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
        var owner = fixture.AddPlayer(player, 1, 1000, PlayerOwnedHousePlan.Starter);
        fixture.Houses.QueueAction(owner, fixture.Portal, EnterBuildingMode);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        var door = fixture.Find(owner, 31, 27, 15313);
        fixture.MoveNear(owner, door);

        fixture.BuildRoom(owner, door, "Parlour", 0);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.IsEmpty(fixture.Saves);
        Assert.AreEqual(1000, owner.Inventory.Items.GetCountById(995));
        Assert.AreSame(PlayerOwnedHousePlan.Starter, ((IPlayerOwnedHouseOwner)owner).HousePlan);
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

        fixture.Houses.QueueFurnitureAction(owner, hotspot, BuildFurniture, 8309);
        await fixture.TickUntil(() => fixture.Saves.Count == 1);
        fixture.Acknowledge();
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.AreEqual(0, owner.Location.Dimension);
        Assert.AreEqual(0, owner.Inventory.Items.GetCountById(960));
        Assert.IsFalse(fixture.Houses.IsInHouse(owner));
        await fixture.Cleanup.ProcessRegionsIfDueAsync(new Dictionary<int, ICharacter> { [owner.Index] = owner });
        Assert.IsNull(fixture.Maps.FindMapRegion(hotspot.Location.RegionId, hotspot.Location.Dimension));
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => owner.Location.Dimension != 0);
        Assert.AreEqual(13581, fixture.Find(owner, 36, 27, 13581).Id);
        Assert.HasCount(1, fixture.Saves);
    }

    private static PlayerOwnedHousePlan ParlourPlan => PlayerOwnedHousePlan.Starter with
    {
        Rooms = PlayerOwnedHousePlan.Starter.Rooms.Add(new(new(4, 3, 0), "Parlour", 0, []))
    };

    private sealed class Fixture : IDisposable
    {
        private static readonly Lazy<ServiceDescriptor> ConstructionRegistration = new(() =>
        {
            var assembly = PluginAssemblyLoader.LoadAll(Path.Join(AppContext.BaseDirectory, "plugins"))
                .Single(plugin => plugin.GetName().Name == "Hagalaz.Game.Scripts");
            var startup = assembly.GetTypes().Single(type => typeof(IPluginStartup).IsAssignableFrom(type) && !type.IsAbstract);
            var registrations = new ServiceCollection();
            ((IPluginStartup)Activator.CreateInstance(startup)!).Configure(registrations);
            return registrations.Single(service => service.ServiceType == typeof(IConstructionSkillService));
        });

        private readonly ServiceProvider _services;
        private readonly CharacterPersistenceState _state = new();
        private readonly ICharacterStore _characters = Substitute.For<ICharacterStore>();
        private readonly Scenario _itemScenario = new();
        public readonly List<CharacterPersistenceReceipt> Saves = [];
        public readonly RsTaskService Scheduler = new(NullLogger<RsTaskService>.Instance);
        public readonly IdleClock Clock = new();
        public readonly CharacterLogoutState Logouts = new();
        public readonly IMapRegionTemplateLoader Loader = Substitute.For<IMapRegionTemplateLoader>();
        public readonly ICharacterDehydrationService Dehydration = Substitute.For<ICharacterDehydrationService>();
        public bool FailNextSave { get; set; }
        public MapRegionService Maps { get; }
        public PlayerOwnedHouseService Houses { get; }
        public IGameObject Portal { get; }

        public MapRegionBackgroundService Cleanup { get; }
        public int? FailNextSpawnOf { get; set; }

        public Fixture(int? missingHotspot = null, bool swapChairMarkers = false)
        {
            foreach (var id in new[] { 960, 1761, 8778, 8782, 8790, 8496, 8502, 8508, 8510 })
            {
                _itemScenario.DefineItem(id, stackable: false);
            }
            var template = Template();
            if (missingHotspot is { } missing)
                template = new MapRegionTemplate(template.RegionId, template.SourceObjects.Where(obj => obj.Id != missing), template.BlockedTiles);
            Loader.LoadAsync(7503, Arg.Any<int[]>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(template));
            var objectService = Substitute.For<IGameObjectService>();
            IReadOnlyDictionary<int, IGameObjectDefinition> objects = new Dictionary<int, IGameObjectDefinition>
            {
                [13405] = Definition(), [13581] = Definition(), [13584] = Definition(), [13587] = Definition(), [13704] = Definition(), [13706] = Definition(), [13707] = Definition(), [13708] = Definition(), [13528] = Definition(), [13578] = Definition(),
                [13551] = Definition(), [13558] = Definition(), [13559] = Definition(), [13573] = Definition(), [13299] = Definition(), [13300] = Definition(),
                [13609] = Definition(), [13588] = Definition(), [13589] = Definition(), [13590] = Definition(), [13597] = Definition(),
                [13603] = Definition()
            };
            objectService.FindGameObjectDefinitionsByIdsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(objects));
            var definitions = Substitute.For<IConstructionCatalog>();
            definitions.Progression.Returns(new ConstructionProgression(1000, 3, 20,
                [new(15, 4), new(30, 5), new(45, 6), new(60, 7)],
                [new(1, 20), new(38, 21), new(44, 22), new(50, 23), new(56, 24), new(62, 25), new(68, 26),
                    new(74, 27), new(80, 28), new(86, 29), new(92, 30), new(96, 31), new(99, 32)]));
            definitions.Rooms.Returns([
                new ConstructionRoomDefinition("Garden", "Garden", 1, 1000, 232, 633),
                new ConstructionRoomDefinition("Parlour", "Parlour", 1, 1000, 232, 639),
                new ConstructionRoomDefinition("Kitchen", "Kitchen", 5, 5000, 234, 639),
                new ConstructionRoomDefinition("DiningRoom", "Dining room", 10, 5000, 236, 639),
                new ConstructionRoomDefinition("Workshop", "Workshop", 15, 10000, 232, 637)
            ]);
            definitions.Hotspots.Returns([
                new("Parlour", "ChairWest", "Chair", swapChairMarkers ? 15412 : 15410),
                new("Parlour", "ChairNorthEast", "Chair", 15411),
                new("Parlour", "ChairEast", "Chair", swapChairMarkers ? 15410 : 15412),
                new("Parlour", "Fireplace", "Fireplace", 15418),
                new("Parlour", "Rug", "Rug", 15413, 15414, 15415),
                new("Parlour", "Bookcase", "Bookcase", 15416),
                new("Parlour", "Curtains", "Curtain", 15419),
                new("Workshop", "Workbench", "Workbench", 15439, 15440),
                new("Kitchen", "Stove", "KitchenStove", 15398),
                new("Kitchen", "Table", "KitchenTable", 15405),
                new("Kitchen", "Shelf", "KitchenShelf", 15399, 15400),
                new("Kitchen", "Barrel", "KitchenBarrel", 15401),
                new("DiningRoom", "Table", "DiningTable", 15298),
                new("DiningRoom", "BenchNorth", "DiningBench", 15299),
                new("DiningRoom", "BenchSouth", "DiningBench", 15300),
            ]);
            definitions.Furniture.Returns([
                new ConstructionFurnitureDefinition("CrudeWoodenChair", 13581, 8309, 1, [new(960, 2)], [1539, 4820], 2, 2347, 8794, 66, FlatpackItemId: 8496),
                new ConstructionFurnitureDefinition("OakChair", 13584, 8312, 19, [new(8778, 2)], [], 0, 2347, 8794, 120, FlatpackItemId: 8502),
                new ConstructionFurnitureDefinition("MahoganyArmchair", 13587, 8315, 50, [new(8782, 2)], [], 0, 2347, 8794, 280, FlatpackItemId: 8508),
                new ConstructionFurnitureDefinition("Firepit", 13528, 8216, 5, [new(2353, 1), new(1761, 2)], [], 0, 2347, 8794, 40, "KitchenStove"),
                new ConstructionFurnitureDefinition("OakKitchenTable", 13578, 8247, 32, [new(8778, 3)], [], 0, 2347, 8794, 180, "KitchenTable", FlatpackItemId: 8530),
                new ConstructionFurnitureDefinition("TeakShelves2", 13551, 8229, 67, [new(8780, 3), new(1761, 6), new(8784, 2)], [], 0,
                    2347, 8794, 930, "KitchenShelf", CompanionObjectId: 13558),
                new ConstructionFurnitureDefinition("PumpAndDrain", 13559, 8230, 7, [new(2353, 5)], [], 0, 2347, 8794, 100, "KitchenSink"),
                new ConstructionFurnitureDefinition("ChefsDelightBarrel", 13573, 8244, 48, [new(8778, 3), new(5755, 8), new(2353, 2)], [], 0,
                    2347, 8794, 224, "KitchenBarrel", FlatpackItemId: 8526, RequiredCookingLevel: 54),
                new ConstructionFurnitureDefinition("OpulentDiningTable", 13299, 8121, 72, [new(8782, 6), new(8790, 4), new(8784, 4), new(8786, 2)],
                    [], 0, 2347, 8794, 3100, "DiningTable", FlatpackItemId: 8560),
                new ConstructionFurnitureDefinition("WoodenDiningBench", 13300, 8108, 10, [new(960, 4)], [1539, 4820], 4,
                    2347, 8794, 115, "DiningBench", FlatpackItemId: 8562),
                new ConstructionFurnitureDefinition("ClayFireplace", 13609, 8325, 3, [new(1761, 3)], [], 0, 2347, 8794, 30, "Fireplace"),
                new ConstructionFurnitureDefinition("BrownRug", 13590, 8316, 2, [new(8790, 2)], [], 0, 2347, 8794, 30,
                    "Rug", CompanionObjectId: 13589, Content: new ConstructionFurnitureContent([], RugCornerObjectId: 13588)),
                new ConstructionFurnitureDefinition("WoodenBookcase", 13597, 8319, 4, [new(960, 4)], [1539, 4820], 4, 2347,
                    8794, 115, "Bookcase", FlatpackItemId: 8510),
                new ConstructionFurnitureDefinition("TornCurtains", 13603, 8322, 2, [new(960, 3), new(8790, 3)], [1539, 4820], 3, 2347,
                    8794, 132, "Curtain"),
                new ConstructionFurnitureDefinition("WoodenWorkbench", 13704, 8375, 17, [new(960, 5)], [1539, 4820], 5, 2347, 8794, 143,
                    "Workbench", FlatpackLevelLimit: 20),
                new ConstructionFurnitureDefinition("SteelFramedWorkbench", 13706, 8377, 46, [new(8778, 6), new(2353, 4)], [], 0,
                    2347, 8794, 440, "Workbench", FlatpackLevelLimit: 60),
                new ConstructionFurnitureDefinition("WorkbenchWithVice", 13707, 8378, 62, [new(8778, 2), new(2353, 1)], [], 0,
                    2347, 8794, 140, "Workbench", "SteelFramedWorkbench", FlatpackLevelLimit: 80),
                new ConstructionFurnitureDefinition("WorkbenchWithLathe", 13708, 8379, 77, [new(8778, 2), new(2353, 1)], [], 0,
                    2347, 8794, 140, "Workbench", "WorkbenchWithVice", FlatpackLevelLimit: 99)
            ]);
            Dehydration.Dehydrate(Arg.Any<ICharacter>()).Returns(new CharacterModel());
            var persistence = Substitute.For<ICharacterPersistenceService>();
            persistence.PersistAsync(Arg.Any<uint>(), Arg.Any<CharacterModel>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    if (FailNextSave)
                    {
                        FailNextSave = false;
                        return Task.FromException<CharacterPersistenceReceipt?>(new InvalidOperationException("Outbox unavailable"));
                    }
                    var receipt = new CharacterPersistenceReceipt(call.Arg<uint>(), Guid.NewGuid(), call.Arg<CharacterModel>().SnapshotRevision);
                    _state.MarkPending(receipt.MasterId, "snapshot", receipt);
                    Saves.Add(receipt);
                    return Task.FromResult<CharacterPersistenceReceipt?>(receipt);
                });
            var scripts = Substitute.For<IGameObjectScriptProvider>();
            scripts.GetGameObjectScriptTypeById(Arg.Any<int>()).Returns(typeof(IGameObjectScript));
            var services = new ServiceCollection()
                .AddLogging()
                .AddSingleton<IItemBuilder>(_itemScenario.Builder)
                .AddTransient(_ =>
                {
                    var script = Substitute.For<IGameObjectScript>();
                    IGameObject? owner = null;
                    script.When(x => x.Initialize(Arg.Any<IGameObject>())).Do(call => owner = call.Arg<IGameObject>());
                    script.When(x => x.OnSpawn()).Do(_ =>
                    {
                        if (FailNextSpawnOf is not { } id || owner?.Id != id)
                            return;
                        FailNextSpawnOf = null;
                        throw new InvalidOperationException("Injected house furniture spawn failure.");
                    });
                    script.CanSuspend().Returns(true);
                    script.CanDestroy().Returns(true);
                    return script;
                })
                .AddSingleton<INpcService>(Substitute.For<INpcService>())
                .AddSingleton<IEntityStore, EntityStore>()
                .AddSingleton<IMapRegionLoadScheduler>(Substitute.For<IMapRegionLoadScheduler>())
                .AddSingleton<IRsTaskService>(Scheduler)
                .AddSingleton(Loader)
                .AddSingleton(objectService)
                .AddSingleton(Dehydration)
                .AddSingleton(persistence)
                .AddSingleton<IConstructionCatalog>(definitions);
            services.Add(ConstructionRegistration.Value);
            _services = services.BuildServiceProvider();
            var builder = new GameObjectBuilder(_services, scripts);
            Maps = new MapRegionService(_services, new LocationBuilder(), builder, Substitute.For<IGroundItemBuilder>(),
                NullLogger<MapRegionService>.Instance, Substitute.For<IMapper>(), _services.GetRequiredService<IMapRegionLoadScheduler>(),
                Scheduler, _services.GetRequiredService<IEntityStore>(), Clock);
            Cleanup = new(Maps, NullLogger<MapRegionBackgroundService>.Instance);
            var scopeFactory = _services.GetRequiredService<IServiceScopeFactory>();
            var snapshots = new CharacterSnapshotCommitter(_state, scopeFactory, NullLogger<CharacterSnapshotCommitter>.Instance);
            Houses = new(Maps, Cleanup, builder, _services.GetRequiredService<IConstructionSkillService>(), definitions, _characters, Logouts,
                snapshots, scopeFactory, Scheduler, NullLogger<PlayerOwnedHouseService>.Instance);
            var entrance = Location.Create(2951, 3222, 0);
            var region = Maps.GetOrCreateMapRegion(entrance.RegionId, 0);
            region.MarkReady();
            Portal = builder.Create().WithId(15478).WithLocation(entrance).WithDefinition(Definition()).Build();
            region.Add(Portal);
        }

        public ICharacter AddPlayer(Scenario player, uint id, int coins, PlayerOwnedHousePlan? plan = null)
        {
            var character = player.Owner;
            var session = Substitute.For<IGameSession>();
            var inventory = new InventoryContainer(character, 28, Maps, Substitute.For<IGroundItemBuilder>(), player.Builder);
            character.MasterId.Returns(id);
            character.Session.Returns(session);
            character.Location.Returns(Location.Create(2953, 3224, 0));
            ((IPlayerOwnedHouseOwner)character).HousePlan = plan ?? PlayerOwnedHousePlan.Unowned;
            var statistics = new CharacterStatistics(character, Options.Create(new CombatOptions()),
                Options.Create(new SkillOptions { ExpRate = 1 }), Substitute.For<IHitSplatBuilder>(), new CreatureCombatRules());
            character.Statistics.Returns(statistics);
            character.Inventory.Returns(inventory);
            var pouch = new MoneyPouchContainer(character, player.Builder);
            character.MoneyPouch.Returns(pouch);
            var bus = new InMemoryEventBus();
            character.RegisterEventHandler(Arg.Any<EventHappened<WalkAllowEvent>>()).Returns(call => bus.Listen(call.Arg<EventHappened<WalkAllowEvent>>()));
            character.RegisterEventHandler(Arg.Any<EventHappened<CreatureLocationChangedEvent>>()).Returns(call => bus.Listen(call.Arg<EventHappened<CreatureLocationChangedEvent>>()));
            character.RegisterEventHandler(Arg.Any<EventHappened<CreatureDestroyedEvent>>()).Returns(call => bus.Listen(call.Arg<EventHappened<CreatureDestroyedEvent>>()));
            character.UnregisterEventHandler<WalkAllowEvent>(Arg.Any<EventHappened>()).Returns(call => bus.StopListen<WalkAllowEvent>(call.Arg<EventHappened>()));
            character.UnregisterEventHandler<CreatureLocationChangedEvent>(Arg.Any<EventHappened>())
                .Returns(call => bus.StopListen<CreatureLocationChangedEvent>(call.Arg<EventHappened>()));
            character.UnregisterEventHandler<CreatureDestroyedEvent>(Arg.Any<EventHappened>()).Returns(call => bus.StopListen<CreatureDestroyedEvent>(call.Arg<EventHappened>()));
            var movement = Substitute.For<IMovement>();
            character.Movement.Returns(movement);
            movement.When(value => value.Teleport(Arg.Any<ITeleport>())).Do(call =>
            {
                var previous = character.Location;
                character.Location.Returns(call.Arg<ITeleport>().Location);
                bus.SendEvent(new CreatureLocationChangedEvent(character, previous));
            });
            _characters.FindByMasterId(id).Returns(character);
            _state.InitializeRevision(id, 0);
            if (coins > 0)
                Give(character, 995, coins);
            return character;
        }

        public void Give(ICharacter character, int id, int count) =>
            Assert.IsTrue(character.Inventory.AddItem(_itemScenario.Builder.Create().WithId(id).WithCount(count).Build()));

        public void GiveHouseSupply(ICharacter character, int id)
        {
            _itemScenario.DefineItemScript(id, Substitute.For<IItemScript, IHouseSupplyItemScript>());
            Give(character, id, 1);
        }

        public IGameObject Find(ICharacter character, int x, int y, int id) =>
            Maps.FindMapRegion(character.Location.RegionId, character.Location.Dimension)!.FindGameObjects(x, y, 0).Single(obj => obj.Id == id);

        public void MoveNear(ICharacter character, IGameObject target) =>
            character.Location.Returns(Location.Create(target.Location.X - 1, target.Location.Y, 0, target.Location.Dimension));

        public void BuildRoom(ICharacter character, IGameObject target, string key, int rotation)
        {
            var option = Houses.FindRoomOptions(character, target, PlayerOwnedHouseAction.BuildRoom)
                .Single(option => option.RoomKey == key && option.Rotation == rotation);
            Houses.QueueRoomAction(character, target, PlayerOwnedHouseAction.BuildRoom, option);
        }

        public void Acknowledge()
        {
            var receipt = Saves[^1];
            _state.Acknowledge(receipt.MasterId, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        }

        public void AcknowledgeNextCapture(ICharacter character)
        {
            var revision = _state.NextRevision(character.MasterId);
            var receipt = new CharacterPersistenceReceipt(character.MasterId, Guid.NewGuid(), revision);
            _state.MarkPending(character.MasterId, "retry", receipt);
            _state.Acknowledge(receipt.MasterId, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        }

        public async Task TickUntil(Func<bool> done)
        {
            for (var tick = 0; tick < 100; tick++)
            {
                Scheduler.Tick();
                if (done())
                    return;
                await Task.Delay(1);
            }
            Assert.Fail("The scheduled house interaction did not finish.");
        }

        public static MapRegionTemplate Template() => new(7503,
        [
            new(15361, 3, 11, 0, 1, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15313, 7, 11, 0, 2, ShapeType.Wall, Definition(), true),
            new(15314, 7, 12, 0, 2, ShapeType.Wall, Definition(), true),
            new(15314, 3, 15, 0, 1, ShapeType.Wall, Definition(), true),
            new(15313, 4, 15, 0, 1, ShapeType.Wall, Definition(), true),
            new(15314, 0, 59, 0, 0, ShapeType.Wall, Definition(), true),
            new(15313, 0, 60, 0, 0, ShapeType.Wall, Definition(), true),
            new(15313, 3, 40, 0, 3, ShapeType.Wall, Definition(), true),
            new(15314, 4, 40, 0, 3, ShapeType.Wall, Definition(), true),
            new(15314, 3, 47, 0, 1, ShapeType.Wall, Definition(), true),
            new(15313, 4, 47, 0, 1, ShapeType.Wall, Definition(), true),
            new(15439, 3, 44, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15440, 3, 43, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15410, 2, 60, 0, 2, ShapeType.GroundDefault, Definition(), true),
            new(15411, 5, 60, 0, 1, ShapeType.GroundDefault, Definition(), true),
            new(15412, 4, 59, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15418, 3, 63, 0, 1, ShapeType.ComplexGroundDecoration, Definition(), true),
            .. ParlourDecoration(),
            new(15398, 19, 63, 0, 1, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15399, 23, 62, 0, 2, ShapeType.WallDecorationStraightZOffset, Definition(), true),
            new(15400, 17, 63, 0, 1, ShapeType.WallDecorationStraightZOffset, Definition(), true),
            new(15400, 22, 63, 0, 1, ShapeType.WallDecorationStraightZOffset, Definition(), true),
            new(15401, 16, 62, 0, 3, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15404, 23, 59, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15402, 16, 56, 0, 0, ShapeType.GroundDecoration, Definition(), true),
            new(15403, 22, 56, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15405, 19, 59, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15298, 34, 59, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15299, 34, 61, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15299, 35, 61, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15299, 36, 61, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15299, 37, 61, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15300, 34, 58, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15300, 35, 58, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15300, 36, 58, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15300, 37, 58, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15301, 35, 63, 0, 1, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15302, 32, 58, 0, 0, ShapeType.WallDecorationStraightZOffset, Definition(), true),
            new(15304, 32, 56, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true),
            new(15313, 39, 59, 0, 2, ShapeType.Wall, Definition(), true),
            new(15314, 39, 60, 0, 2, ShapeType.Wall, Definition(), true),
            new(15314, 16, 59, 0, 0, ShapeType.Wall, Definition(), true),
            new(15313, 16, 60, 0, 0, ShapeType.Wall, Definition(), true),
            new(15313, 19, 56, 0, 3, ShapeType.Wall, Definition(), true),
            new(15314, 20, 56, 0, 3, ShapeType.Wall, Definition(), true)
        ], []);

        private static IEnumerable<MapRegionTemplateObject> ParlourDecoration()
        {
            foreach (var (id, x, y, rotation) in new[]
            {
                (15413, 3, 3, 2), (15413, 3, 4, 2), (15413, 4, 3, 2), (15413, 4, 4, 2),
                (15414, 2, 3, 3), (15414, 2, 4, 3), (15414, 3, 2, 2), (15414, 3, 5, 0),
                (15414, 4, 2, 2), (15414, 4, 5, 0), (15414, 5, 3, 1), (15414, 5, 4, 1),
                (15415, 2, 2, 3), (15415, 2, 5, 0), (15415, 5, 2, 2), (15415, 5, 5, 1)
            })
                yield return new(id, x, 56 + y, 0, rotation, ShapeType.GroundDecoration, Definition(), true);

            yield return new(15416, 0, 57, 0, 0, ShapeType.ComplexGroundDecoration, Definition(), true);
            yield return new(15416, 7, 57, 0, 2, ShapeType.ComplexGroundDecoration, Definition(), true);
            foreach (var (x, y, rotation) in new[] { (0, 2, 0), (0, 5, 0), (2, 0, 3), (2, 7, 1), (5, 0, 3), (5, 7, 1), (7, 2, 2), (7, 5, 2) })
                yield return new(15419, x, 56 + y, 0, rotation, ShapeType.WallDecorationStraightZOffset, Definition(), true);
        }

        private static IGameObjectDefinition Definition()
        {
            var definition = Substitute.For<IGameObjectDefinition>();
            definition.SizeX.Returns(1);
            definition.SizeY.Returns(1);
            return definition;
        }

        public void Dispose()
        {
            Cleanup.Dispose();
            _services.Dispose();
            _itemScenario.Dispose();
        }
    }

    private sealed class IdleClock : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _timestamp;
        public void Advance(TimeSpan amount) => _timestamp += amount.Ticks;
    }
}
