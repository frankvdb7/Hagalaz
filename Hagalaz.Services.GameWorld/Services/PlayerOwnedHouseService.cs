using Hagalaz.Characters.Messages.Model;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class PlayerOwnedHouseService(
    MapRegionService maps,
    IConstructionSkillService construction,
    IConstructionCatalog catalog,
    CharacterSnapshotCommitter snapshots,
    IServiceScopeFactory scopeFactory,
    IRsTaskService scheduler,
    HouseVisitService visits,
    ILogger<PlayerOwnedHouseService> logger) : IPlayerOwnedHouseService
{
    private const int EntrancePortal = 15478;
    private readonly HashSet<ICharacter> _pending = new(ReferenceEqualityComparer.Instance);

    public bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } || !visits.IsCurrentTarget(character, target))
            return false;

        var pending = _pending.Contains(character);
        var (x, y, z, dimension) = (target.Location.X, target.Location.Y, target.Location.Z, target.Location.Dimension);
        if (action is BuyHouse or Enter or EnterBuildingMode)
        {
            var entrance = plan.Entrance is null ? BuyHouse : Enter;
            return !pending && target.Id == EntrancePortal && (x, y, z, dimension) == (2951, 3222, 0, 0) &&
                (action == EnterBuildingMode ? Enter : action) == entrance;
        }

        if (!visits.TryGetValue(character, out var visit) || visit.Scene.Region.BaseLocation.Dimension != dimension ||
            visit.Scene.Region.Id != target.Location.RegionId || visit.Leaving)
            return false;

        if (action == Leave)
            return visit.Scene.IsExit(target);

        if (pending || (!visit.BuildingMode && action != MakeFlatpack))
            return false;

        if (action == RemoveRoom)
            return visit.Scene.IsExit(target);

        if (action == BuildRoom)
            return visit.Scene.CanBuildAtDoor(target);

        var slot = visit.Scene.FindFurnitureTarget(target);
        if (slot is null)
            return false;

        return action switch
        {
            MakeFlatpack => slot.Recipe is { FlatpackLevelLimit: > 0 },
            UpgradeFurniture => slot.Recipe is not null && FurnitureChoices(slot).Any(),
            RemoveFurniture => slot.Recipe is not null,
            BuildFurniture or InstallFlatpack => slot.Recipe is null,
            _ => false
        };
    }

    public IReadOnlyList<int> FindFurnitureProducts(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action is not (BuildFurniture or UpgradeFurniture or MakeFlatpack) || !CanPerformAction(character, target, action))
            return [];

        var visit = visits.Get(character);
        var slot = visit.Scene.FindFurnitureTarget(target);
        if (slot is null)
            return [];

        IEnumerable<ConstructionFurnitureDefinition> recipes;
        if (action == MakeFlatpack)
        {
            if (slot.Recipe is not { } workbench)
                return [];
            recipes = FlatpackProducts(workbench);
        }
        else
            recipes = FurnitureChoices(slot);
        return recipes.Select(recipe => recipe.PreviewItemId).ToArray();
    }

    private IEnumerable<ConstructionFurnitureDefinition> FlatpackProducts(ConstructionFurnitureDefinition workbench) =>
        catalog.Furniture.Where(recipe => recipe.FlatpackItemId != 0 && recipe.RequiredLevel <= workbench.FlatpackLevelLimit);

    private IEnumerable<ConstructionFurnitureDefinition> FurnitureChoices(HouseScene.FurnitureSlot slot) =>
        catalog.Furniture.Where(recipe => recipe.HotspotGroup == slot.Definition.FurnitureGroup && recipe.PredecessorKey == slot.Recipe?.Key);

    public void QueueAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        switch (action)
        {
            case BuyHouse:
            case Enter:
            case EnterBuildingMode:
                scheduler.Schedule(new RsAsyncTask(token => ExecutePortalActionAsync(character, target, action, token)));
                break;
            case Leave:
                scheduler.Schedule(new RsAsyncTask(_ => ExecuteLeave(character, target)));
                break;
            case RemoveFurniture:
                scheduler.Schedule(new RsAsyncTask(token => ExecuteRemoveFurnitureAsync(character, target, token)));
                break;
        }
    }

    public void QueueRoomAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseRoomOption option)
    {
        if (action is BuildRoom or RemoveRoom)
            scheduler.Schedule(new RsAsyncTask(token => ExecuteRoomEditAsync(character, target, action, option, token)));
    }

    public void QueueFurnitureAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int previewItemId)
    {
        if (action is BuildFurniture or UpgradeFurniture)
            scheduler.Schedule(new RsAsyncTask(token => ExecuteFurnitureEditAsync(character, target, action, previewItemId, token)));
        else if (action == MakeFlatpack)
            scheduler.Schedule(new RsAsyncTask(token => ExecuteMakeFlatpackAsync(character, target, previewItemId, token)));
    }

    public void QueueInstallFlatpack(ICharacter character, IGameObject target, int flatpackItemId) =>
        scheduler.Schedule(new RsAsyncTask(token => ExecuteInstallFlatpackAsync(character, target, flatpackItemId, token)));

    public IReadOnlyList<HouseRoomOption> FindRoomOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action is not (BuildRoom or RemoveRoom) || !CanPerformAction(character, target, action) ||
            character is not IPlayerOwnedHouseOwner { HousePlan: { } plan })
            return [];

        var visit = visits.Get(character);
        if (action == RemoveRoom)
            return plan.Rooms.Where(room => CanRemove(plan, room, character, visit))
                .Select(room => new HouseRoomOption(room.RoomKey, room.Position.X, room.Position.Y, room.Rotation, visit.Generation)).ToArray();

        var position = HouseRoomGeometry.PositionOf(target.Location);
        var destination = HouseRoomGeometry.Adjacent(position, target.Rotation);
        if (destination.Floor != 0 || !construction.CanAddRoom(character, destination.X, destination.Y, plan.Rooms.Length))
            return [];

        var source = plan.Rooms.Single(room => room.Position == position);
        var sourceTemplate = (Room(source.RoomKey), (int)source.Rotation);
        return catalog.Rooms.SelectMany(recipe => Enumerable.Range(0, 4)
                .Where(rotation => visit.Scene.Connects(sourceTemplate, (recipe, rotation), target.Rotation))
                .Select(rotation => new HouseRoomOption(recipe.Key.Value, destination.X, destination.Y, rotation, visit.Generation)))
            .ToArray();
    }

    public bool IsInHouse(ICharacter character) => visits.IsInHouse(character);

    public ConstructionFurnitureDefinition? FindInstalledFurniture(ICharacter character, IGameObject target)
    {
        if (!IsInHouse(character) || !visits.IsCurrentTarget(character, target))
            return null;

        return visits.TryGetValue(character, out var visit) ? visit.Scene.FindFurnitureTarget(target)?.Recipe : null;
    }

    internal ILocation? SnapshotReturnTile(ICharacter character) => visits.SnapshotReturnTile(character);

    private async Task ExecutePortalActionAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, CancellationToken token)
    {
        if (!BeginPending(character, target, action))
            return;

        try
        {
            if (action == BuyHouse)
                await PurchaseAsync(character, target, (IPlayerOwnedHouseOwner)character, token);
            else if (!visits.Contains(character))
                await visits.EnterAsync(character, target, action == EnterBuildingMode, token);
        }
        finally
        {
            _pending.Remove(character);
        }
    }

    private Task ExecuteLeave(ICharacter character, IGameObject target)
    {
        if (CanPerformAction(character, target, Leave) && visits.TryGetValue(character, out var visit))
            visits.Close(visit);
        return Task.CompletedTask;
    }

    private bool BeginPending(ICharacter character, IGameObject target, PlayerOwnedHouseAction action) =>
        CanPerformAction(character, target, action) && _pending.Add(character);

    private async Task ExecuteRoomEditAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        HouseRoomOption option, CancellationToken token)
    {
        if (!FindRoomOptions(character, target, action).Contains(option) || !BeginPending(character, target, action))
            return;

        try
        {
            var visit = visits.Get(character);
            if (character is not IPlayerOwnedHouseOwner { HousePlan: { } currentPlan } owner)
                return;

            var position = new HouseRoomPosition(option.X, option.Y, 0);
            ConstructionRoomDefinition? room = null;
            PlayerOwnedHousePlan next;
            if (action == BuildRoom)
            {
                room = Room(option.RoomKey);
                next = currentPlan with { Rooms = currentPlan.Rooms.Add(new HouseRoomPlacement(position, room.Key.Value, (byte)option.Rotation, [])) };
            }
            else
                next = currentPlan with { Rooms = currentPlan.Rooms.Remove(currentPlan.Rooms.Single(room => room.Position == position)) };

            try
            {
                visit.Scene.ValidatePlan(next);
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                ReportUnbuildablePlan(character, exception);
                return;
            }

            if (room is not null && !construction.TryBuildRoom(character, room))
            {
                character.SendChatMessage("You don't meet the requirements for that construction.");
                return;
            }

            owner.HousePlan = next;
            await snapshots.CaptureAndWaitForCommitAsync(character, token);
            if (!visits.IsCurrent(visit))
                return;

            try
            {
                var removedRoom = action == RemoveRoom ? position : (HouseRoomPosition?)null;
                visit.Generation++;
                visit.Scene.RebuildRooms(next, removedRoom);
                if (removedRoom == HouseRoomGeometry.PositionOf(character.Location))
                    MoveToEntrance(character, visit);
                character.UpdateMap(true);
            }
            catch (Exception exception)
            {
                HandleProjectionFailure(character, visit, exception);
            }
        }
        finally
        {
            _pending.Remove(character);
        }
    }

    private async Task ExecuteFurnitureEditAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        int previewItemId, CancellationToken token)
    {
        if (!BeginPending(character, target, action))
            return;

        try
        {
            var visit = visits.Get(character);
            var slot = visit.Scene.FindFurnitureTarget(target);
            var furniture = slot is null ? null : FurnitureChoices(slot).FirstOrDefault(recipe => recipe.PreviewItemId == previewItemId);
            if (slot is null || furniture is null || character is not IPlayerOwnedHouseOwner owner)
                return;

            await SaveFurnitureEditAsync(character, owner, visit, slot, furniture, token);
        }
        finally
        {
            _pending.Remove(character);
        }
    }

    private async Task ExecuteInstallFlatpackAsync(ICharacter character, IGameObject target, int flatpackItemId, CancellationToken token)
    {
        if (!BeginPending(character, target, InstallFlatpack))
            return;

        try
        {
            var visit = visits.Get(character);
            var slot = visit.Scene.FindFurnitureTarget(target);
            var furniture = slot is null ? null : FurnitureChoices(slot)
                .FirstOrDefault(recipe => recipe.FlatpackItemId != 0 && recipe.FlatpackItemId == flatpackItemId);
            if (slot is null || furniture is null)
                return;

            if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner)
                return;
            var next = ChangeFurniture(plan, slot, furniture);
            var prepared = PrepareFurniture(character, visit, slot, furniture, next, token);
            if (prepared is null)
                return;
            if (!construction.TryInstallFlatpack(character, furniture))
            {
                character.SendChatMessage("You don't meet the requirements for that construction.");
                return;
            }

            owner.HousePlan = next;
            await snapshots.CaptureAndWaitForCommitAsync(character, token);
            if (visits.IsCurrent(visit))
                PublishFurniture(character, visit, slot, furniture, prepared);
        }
        finally
        {
            _pending.Remove(character);
        }
    }

    private async Task ExecuteRemoveFurnitureAsync(ICharacter character, IGameObject target, CancellationToken token)
    {
        if (!BeginPending(character, target, RemoveFurniture))
            return;

        try
        {
            if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner)
                return;
            var visit = visits.Get(character);
            var slot = visit.Scene.FindFurnitureTarget(target);
            if (slot?.Recipe is null)
                return;

            var next = ChangeFurniture(plan, slot, null);
            try
            {
                visit.Scene.ValidatePlan(next);
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                ReportUnbuildablePlan(character, exception);
                return;
            }

            owner.HousePlan = next;
            await snapshots.CaptureAndWaitForCommitAsync(character, token);
            if (visits.IsCurrent(visit))
            {
                try
                {
                    visit.Generation++;
                    slot.Remove();
                }
                catch (Exception exception)
                {
                    HandleProjectionFailure(character, visit, exception);
                }
            }
        }
        finally
        {
            _pending.Remove(character);
        }
    }

    private async Task ExecuteMakeFlatpackAsync(ICharacter character, IGameObject target, int previewItemId, CancellationToken token)
    {
        if (!BeginPending(character, target, MakeFlatpack))
            return;

        try
        {
            var visit = visits.Get(character);
            var slot = visit.Scene.FindFurnitureTarget(target);
            var product = slot?.Recipe is { } workbench ? FlatpackProducts(workbench)
                .FirstOrDefault(recipe => recipe.PreviewItemId == previewItemId) : null;
            if (product is null)
                return;

            if (construction.TryMakeFlatpack(character, product))
                await snapshots.CaptureAndWaitForCommitAsync(character, token);
            else
                character.SendChatMessage("You don't meet the requirements to make that flatpack.");
        }
        finally
        {
            _pending.Remove(character);
        }
    }

    private async Task SaveFurnitureEditAsync(ICharacter character, IPlayerOwnedHouseOwner owner, HouseVisit visit,
        HouseScene.FurnitureSlot slot, ConstructionFurnitureDefinition furniture, CancellationToken token)
    {
        if (owner.HousePlan is not { } currentPlan)
            return;

        var next = ChangeFurniture(currentPlan, slot, furniture);
        var prepared = PrepareFurniture(character, visit, slot, furniture, next, token);
        if (prepared is null)
            return;

        if (!construction.TrySpendFurnitureMaterials(character, furniture))
        {
            character.SendChatMessage("You don't meet the requirements for that construction.");
            return;
        }

        owner.HousePlan = next;
        construction.AwardFurnitureExperience(character, furniture);
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (visits.IsCurrent(visit))
            PublishFurniture(character, visit, slot, furniture, prepared);
    }

    private IGameObject?[]? PrepareFurniture(ICharacter character, HouseVisit visit, HouseScene.FurnitureSlot slot,
        ConstructionFurnitureDefinition furniture, PlayerOwnedHousePlan next, CancellationToken token)
    {
        try
        {
            visit.Scene.ValidatePlan(next);
            return slot.Prepare(furniture);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            ReportUnbuildablePlan(character, exception);
            return null;
        }
    }

    private void PublishFurniture(ICharacter character, HouseVisit visit, HouseScene.FurnitureSlot slot,
        ConstructionFurnitureDefinition furniture, IGameObject?[] prepared)
    {
        try
        {
            visit.Generation++;
            slot.Place(furniture, prepared);
        }
        catch (Exception exception)
        {
            HandleProjectionFailure(character, visit, exception);
        }
    }

    private void HandleProjectionFailure(ICharacter character, HouseVisit visit, Exception exception)
    {
        logger.LogError(exception, "House projection failed after saving construction for {MasterId}", character.MasterId);
        visits.Close(visit);
        character.SendChatMessage("Your construction was saved. Re-enter your house to reload it.");
    }

    private async Task PurchaseAsync(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner, CancellationToken token)
    {
        var plan = PlayerOwnedHousePlan.Starter;
        try
        {
            var templates = await maps.LoadMappedRegionTemplatesAsync(HouseScene.Mappings(plan, catalog), token);
            IReadOnlyDictionary<int, IGameObjectDefinition> definitions;
            await using (var scope = scopeFactory.CreateAsyncScope())
                definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
                    .FindGameObjectDefinitionsByIdsAsync([HouseScene.ExitPortal], token);

            token.ThrowIfCancellationRequested();
            if (!visits.IsCurrentTarget(character, target))
                return;
            HouseScene.ValidatePlan(plan, catalog, templates, definitions);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            ReportUnbuildablePlan(character, exception);
            return;
        }

        if (!construction.TryBuyHouse(character))
        {
            character.SendChatMessage("You don't meet the requirements for that construction.");
            return;
        }

        owner.HousePlan = plan;
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (visits.IsCurrentCharacter(character))
            character.SendChatMessage("You bought a house. Use the portal to enter.");
    }

    private void ReportUnbuildablePlan(ICharacter character, Exception exception)
    {
        logger.LogWarning(exception, "Rejected unbuildable house plan for {MasterId}", character.MasterId);
        character.SendChatMessage("That construction cannot be placed in your house.");
    }

    private bool CanRemove(PlayerOwnedHousePlan plan, HouseRoomPlacement room, ICharacter character, HouseVisit visit) =>
        room.Position != plan.Entrance && room.Position != HouseRoomGeometry.PositionOf(character.Location) &&
        visit.Scene.IsConnected(plan with { Rooms = plan.Rooms.Remove(room) });

    private ConstructionRoomDefinition Room(string key) => catalog.Rooms.Single(room => room.Key == new ConstructionRoomKey(key));

    private static PlayerOwnedHousePlan ChangeFurniture(PlayerOwnedHousePlan plan, HouseScene.FurnitureSlot slot, ConstructionFurnitureDefinition? recipe)
    {
        var room = plan.Rooms.Single(room => room.Position == slot.Position);
        var furnishings = room.Furnishings.RemoveAll(furnishing => furnishing.HotspotKey == slot.Definition.Key);
        if (recipe is not null)
            furnishings = furnishings.Add(new HouseFurnishing(slot.Definition.Key, recipe.Key.Value));
        return plan with { Rooms = plan.Rooms.Replace(room, room with { Furnishings = furnishings }) };
    }

    private static void MoveToEntrance(ICharacter character, HouseVisit visit)
    {
        var exit = visit.Scene.ExitLocation;
        character.Movement.Teleport(Teleport.Create(Location.Create(exit.X - 1, exit.Y, exit.Z, exit.Dimension)));
    }

}
