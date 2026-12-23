using AutoMapper;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Characters.Messages;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Builders.HitSplat;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Data;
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
public sealed class PlayerOwnedHouseVisitTests
{
    [TestMethod]
    public async Task Enter_RejectsMissingTemplateHotspotWithoutAllocatingAnInstance()
    {
        using var fixture = new Fixture(missingHotspot: 15412);
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, ParlourPlan);

        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);

        Assert.AreEqual(0, owner.Location.Dimension);
        Assert.IsFalse(fixture.Houses.IsInHouse(owner));
        Assert.AreEqual(1, fixture.Maps.FindAllDimensions().Count);
        owner.Received(1).SendChatMessage(Arg.Is<string>(message => message != null && message.Contains("can't open that house layout right now")));
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task HouseSupplies_CannotTransferOrPersistAndExpireWhenLeaving(bool teleport, bool throwOnInventoryNotification)
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseTestData.StarterPlan);
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => fixture.Houses.IsInHouse(owner));
        fixture.GiveHouseSupply(owner, 7740);
        fixture.GiveHouseSupply(owner, 7754);
        fixture.Give(owner, 1917, 1);
        fixture.Give(owner, 1927, 1);
        fixture.Give(owner, 1925, 1);
        fixture.Give(owner, 1923, 1);
        var inventory = (InventoryContainer)owner.Inventory;
        var draft = inventory.Items.GetById(7740)!;
        Assert.IsNotNull(draft);
        Assert.IsFalse(inventory.TryTransferItemTo(Substitute.For<IItemContainer>(), draft, 1));
        Assert.IsFalse(inventory.DropItem(draft));
        CollectionAssert.AreEqual(new[] { 1917, 1927, 1925, 1923 }, inventory.Dehydrate().Select(item => item.ItemId).ToArray());

        if (throwOnInventoryNotification)
        {
            var eventManager = Substitute.For<IEventManager>();
            owner.EventManager.Returns(eventManager);
            eventManager.When(manager => manager.SendEvent(Arg.Any<InventoryChangedEvent>()))
                .Do(_ => throw new InvalidOperationException("Injected inventory notification failure."));
        }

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
        Assert.AreEqual(0, inventory.Items.GetCountById(7754));
        Assert.AreEqual(1, inventory.Items.GetCountById(1917));
        Assert.AreEqual(1, inventory.Items.GetCountById(1927));
        Assert.AreEqual(1, inventory.Items.GetCountById(1925));
        Assert.AreEqual(1, inventory.Items.GetCountById(1923));
    }

    [TestMethod]
    public void HouseLayout_RoundTripsThroughTheTypedSnapshot()
    {
        using var fixture = new Fixture();
        using var player = CreatePlayer();
        using var restored = CreatePlayer();
        var binding = new PlayerOwnedHouseSnapshot();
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
        var owner = fixture.AddPlayer(player, 1, 0, PlayerOwnedHouseTestData.StarterPlan);
        ((IDehydratable<HydratedDetailsDto>)owner).Dehydrate().Returns(_ =>
            new HydratedDetailsDto { CoordX = owner.Location.X, CoordY = owner.Location.Y, CoordZ = owner.Location.Z });
        var details = new DetailsDehydrator(fixture.Visits);
        var snapshots = new CharacterDehydrationService([new PlayerOwnedHouseSnapshot(), details]);
        fixture.Houses.QueueAction(owner, fixture.Portal, Enter);
        await fixture.TickUntil(() => fixture.Houses.IsInHouse(owner));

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
        var other = fixture.AddPlayer(second, 2, 0, PlayerOwnedHouseTestData.StarterPlan);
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
        Assert.AreEqual((2953, 3224, 0), (fixture.Visits.SnapshotReturnTile(owner)!.X, fixture.Visits.SnapshotReturnTile(owner)!.Y, fixture.Visits.SnapshotReturnTile(owner)!.Dimension));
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

        var dehydration = new CharacterDehydrationService([new PlayerOwnedHouseSnapshot(), new ItemCollectionDehydrator()]);
        fixture.Dehydration.Dehydrate(character).Returns(_ => dehydration.Dehydrate(character));
        var worker = fixture.CreateDehydrationWorker();
        var flush = worker.FlushAsync(force: false, CancellationToken.None);
        await fixture.TickUntil(() => fixture.PersistedSnapshots.Count == 1);
        await flush;

        var snapshot = fixture.PersistedSnapshots.Single();
        Assert.AreEqual(PlayerOwnedHouseTestData.StarterPlan.Entrance, snapshot.HousePlan?.Entrance);
        Assert.AreEqual("Garden", snapshot.HousePlan?.Rooms.Single().RoomKey);
        Assert.AreEqual(1000, snapshot.ItemCollection.Inventory.Single(item => item.ItemId == 995).Count);
        Assert.IsFalse(fixture.Houses.CanPerformAction(character, fixture.Portal, Enter));
        fixture.Acknowledge();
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
        var character = fixture.AddPlayer(player, 1, 1000, action == Enter ? PlayerOwnedHouseTestData.StarterPlan : PlayerOwnedHousePlan.Unowned);
        var release = new TaskCompletionSource<MapRegionTemplate>(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Loader.LoadAsync(7503, Arg.Any<int[]>(), Arg.Any<CancellationToken>()).Returns(release.Task);
        fixture.Houses.QueueAction(character, fixture.Portal, action);
        fixture.Scheduler.Tick();
        _ = fixture.Loader.Received(1).LoadAsync(7503, Arg.Any<int[]>(), Arg.Any<CancellationToken>());

        Assert.AreEqual(LogoutStartStatus.NeedsDetach, fixture.Logouts.TryBeginLogout(character).Status);
        release.SetResult(Fixture.Template());
        await fixture.TickUntil(() => fixture.Scheduler.Tasks.Count == 0);
        Assert.AreEqual(0, character.Location.Dimension);
        Assert.AreEqual(1, fixture.Maps.FindAllDimensions().Count);
        Assert.AreEqual(1000, character.Inventory.Items.GetCountById(995));
        Assert.IsEmpty(fixture.Saves);
    }

}
