using Hagalaz.Characters.Messages.Model;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.GameObjects;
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
    MapRegionBackgroundService regionCleanup,
    IGameObjectBuilder objects,
    IConstructionSkillService construction,
    IConstructionCatalog catalog,
    ICharacterStore characters,
    CharacterLogoutState logouts,
    CharacterPersistenceState snapshots,
    IServiceScopeFactory scopeFactory,
    IRsTaskService scheduler,
    ILogger<PlayerOwnedHouseService> logger) : IPlayerOwnedHouseService
{
    private const int EntrancePortal = 15478;
    private static readonly ILocation ReturnTile = Location.Create(2953, 3224, 0);
    private readonly Dictionary<ICharacter, Visit> _visits = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<ICharacter> _pending = new(ReferenceEqualityComparer.Instance);

    public bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } || !IsCurrent(character, target))
            return false;

        var pending = _pending.Contains(character);
        var (x, y, z, dimension) = (target.Location.X, target.Location.Y, target.Location.Z, target.Location.Dimension);
        if (action is BuyHouse or Enter or EnterBuildingMode)
        {
            var entrance = plan.Entrance is null ? BuyHouse : Enter;
            return !pending && target.Id == EntrancePortal && (x, y, z, dimension) == (2951, 3222, 0, 0) &&
                (action == EnterBuildingMode ? Enter : action) == entrance;
        }

        if (!_visits.TryGetValue(character, out var visit) || visit.Scene.Region.BaseLocation.Dimension != dimension ||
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

        var slot = _visits[character].Scene.FindFurnitureTarget(target)!;
        var recipes = action == MakeFlatpack ? FlatpackProducts(slot.Recipe!) : FurnitureChoices(slot);
        return recipes.Select(recipe => recipe.PreviewItemId).ToArray();
    }

    private IEnumerable<ConstructionFurnitureDefinition> FlatpackProducts(ConstructionFurnitureDefinition workbench) =>
        catalog.Furniture.Where(recipe => recipe.FlatpackItemId != 0 && recipe.RequiredLevel <= workbench.FlatpackLevelLimit);

    private IEnumerable<ConstructionFurnitureDefinition> FurnitureChoices(HouseScene.FurnitureSlot slot) =>
        catalog.Furniture.Where(recipe => recipe.HotspotGroup == slot.Definition.FurnitureGroup && recipe.PredecessorKey == slot.Recipe?.Key);

    public void QueueAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action is BuyHouse or Enter or EnterBuildingMode or RemoveFurniture or Leave)
            Schedule(character, target, action);
    }

    public void QueueRoomAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseRoomOption option)
    {
        if (action is BuildRoom or RemoveRoom)
            Schedule(character, target, action, roomOption: option);
    }

    public void QueueFurnitureAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int previewItemId)
    {
        if (action is BuildFurniture or UpgradeFurniture or MakeFlatpack)
            Schedule(character, target, action, previewItemId: previewItemId);
    }

    public void QueueInstallFlatpack(ICharacter character, IGameObject target, int flatpackItemId) =>
        Schedule(character, target, InstallFlatpack, flatpackItemId: flatpackItemId);

    private void Schedule(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int? previewItemId = null,
        int? flatpackItemId = null, HouseRoomOption? roomOption = null) =>
        scheduler.Schedule(new RsAsyncTask(token => ExecuteAsync(character, target, action, previewItemId, flatpackItemId, roomOption, token)));

    public IReadOnlyList<HouseRoomOption> FindRoomOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action is not (BuildRoom or RemoveRoom) || !CanPerformAction(character, target, action) ||
            character is not IPlayerOwnedHouseOwner { HousePlan: { } plan })
            return [];

        var visit = _visits[character];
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
                .Select(rotation => new HouseRoomOption(recipe.Key, destination.X, destination.Y, rotation, visit.Generation)))
            .ToArray();
    }

    public bool IsInHouse(ICharacter character) =>
        _visits.TryGetValue(character, out var visit) && !visit.Leaving && !logouts.IsPending(character) &&
        character.Location.Dimension == visit.Scene.Region.BaseLocation.Dimension && character.Location.RegionId == visit.Scene.Region.Id;

    public ConstructionFurnitureDefinition? FindInstalledFurniture(ICharacter character, IGameObject target)
    {
        if (!IsInHouse(character) || !IsCurrent(character, target))
            return null;

        return _visits[character].Scene.FindFurnitureTarget(target)?.Recipe;
    }

    internal ILocation? SnapshotReturnTile(ICharacter character) =>
        _visits.TryGetValue(character, out var visit) && character.Location.Dimension == visit.Scene.Region.BaseLocation.Dimension
            ? ReturnTile : null;

    internal void Release(ICharacter character)
    {
        if (!_visits.Remove(character, out var visit))
            return;

        regionCleanup.ReclaimWhenVacant(visit.Dimension);

        var supplies = character.Inventory.Items.Where(item => item?.ItemScript.IsHouseSupply == true).ToArray();
        foreach (var item in supplies)
            character.Inventory.TryRemoveItemExact(item!, character.Inventory.Items.GetInstanceSlot(item!));

        if (visit.WalkHandler is { } walkHandler)
            character.UnregisterEventHandler<WalkAllowEvent>(walkHandler);
        if (visit.LocationHandler is { } locationHandler)
            character.UnregisterEventHandler<CreatureLocationChangedEvent>(locationHandler);
        if (visit.DestroyHandler is { } destroyHandler)
            character.UnregisterEventHandler<CreatureDestroyedEvent>(destroyHandler);
    }

    private bool IsCurrent(ICharacter character, IGameObject target) =>
        ReferenceEquals(characters.FindByMasterId(character.MasterId), character) && !logouts.IsPending(character) &&
        character.Location.Dimension == target.Location.Dimension && character.Location.Z == target.Location.Z &&
        character.Location.WithinDistance(target.Location, target.Id == EntrancePortal ? 6 : 3) &&
        maps.FindMapRegion(target.Location.RegionId, target.Location.Dimension) is { State: MapRegionState.Ready } region &&
        region.FindGameObjects(target.Location.RegionLocalX, target.Location.RegionLocalY, target.Location.Z).Any(obj => ReferenceEquals(obj, target));

    private async Task ExecuteAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int? previewItemId, int? flatpackItemId,
        HouseRoomOption? roomOption, CancellationToken token)
    {
        if (!CanPerformAction(character, target, action))
            return;

        if (action is BuildRoom or RemoveRoom && (roomOption is null || !FindRoomOptions(character, target, action).Contains(roomOption)))
            return;

        if (action == Leave)
        {
            CloseVisit(character, _visits[character]);
            return;
        }

        if (!_pending.Add(character))
            return;

        try
        {
            if (action is Enter or EnterBuildingMode)
            {
                if (!_visits.ContainsKey(character))
                    await EnterAsync(character, target, action == EnterBuildingMode, token);
                return;
            }

            var owner = (IPlayerOwnedHouseOwner)character;
            if (action == BuyHouse)
            {
                await PurchaseAsync(character, target, owner, token);
                return;
            }

            var active = _visits[character];
            var slot = active.Scene.FindFurnitureTarget(target);
            if (action == MakeFlatpack)
            {
                var product = FlatpackProducts(slot!.Recipe!).FirstOrDefault(recipe => recipe.PreviewItemId == previewItemId);
                if (product is null)
                    return;
                if (construction.TryMakeFlatpack(character, product))
                    await SaveChangeAsync(character, token);
                else
                    character.SendChatMessage("You don't meet the requirements to make that flatpack.");
                return;
            }

            var plan = owner.HousePlan!;
            ConstructionFurnitureDefinition? furniture = null;
            if (action is BuildFurniture or UpgradeFurniture or InstallFlatpack)
            {
                furniture = FurnitureChoices(slot!).FirstOrDefault(recipe => action == InstallFlatpack
                    ? recipe.FlatpackItemId != 0 && recipe.FlatpackItemId == flatpackItemId
                    : recipe.PreviewItemId == previewItemId);
                if (furniture is null)
                    return;
            }

            var selectedPosition = roomOption is null ? default : new HouseRoomPosition(roomOption.X, roomOption.Y, 0);
            var recipe = action == BuildRoom ? Room(roomOption!.RoomKey) : null;
            var next = action switch
            {
                BuildRoom => plan with { Rooms = plan.Rooms.Add(new HouseRoomPlacement(selectedPosition, recipe!.Key, (byte)roomOption!.Rotation, [])) },
                RemoveRoom => plan with { Rooms = plan.Rooms.Remove(plan.Rooms.Single(room => room.Position == selectedPosition)) },
                BuildFurniture or UpgradeFurniture or InstallFlatpack or RemoveFurniture => ChangeFurniture(plan, slot!, furniture),
                _ => throw new InvalidOperationException($"Unexpected housing action {action}.")
            };
            IGameObject?[]? prepared = null;
            try
            {
                active.Scene.ValidatePlan(next);
                if (furniture is not null)
                    prepared = slot!.Prepare(furniture);
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                ReportUnbuildablePlan(character, exception);
                return;
            }

            if (!TryPerformConstruction(character, action, furniture, recipe))
            {
                character.SendChatMessage("You don't meet the requirements for that construction.");
                return;
            }

            owner.HousePlan = next;
            if (action is BuildFurniture or UpgradeFurniture)
                construction.AwardFurnitureExperience(character, furniture!);

            await SaveChangeAsync(character, token);
            if (active.Leaving || !_visits.TryGetValue(character, out var current) || !ReferenceEquals(active, current) ||
                !maps.IsCurrentMapRegion(active.Scene.Region.Id, active.Scene.Region.BaseLocation.Dimension, active.Scene.Region))
                return;

            try
            {
                PublishConstruction(character, active, action, next, selectedPosition, slot, furniture, prepared);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "House projection failed after saving construction for {MasterId}", character.MasterId);
                CloseVisit(character, active);
                character.SendChatMessage("Your construction was saved. Re-enter your house to reload it.");
            }
        }
        finally
        {
            _pending.Remove(character);
        }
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
            if (!IsCurrent(character, target))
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
        await SaveChangeAsync(character, token);
        if (ReferenceEquals(characters.FindByMasterId(character.MasterId), character) && !logouts.IsPending(character))
            character.SendChatMessage("You bought a house. Use the portal to enter.");
    }

    private void ReportUnbuildablePlan(ICharacter character, Exception exception)
    {
        logger.LogWarning(exception, "Rejected unbuildable house plan for {MasterId}", character.MasterId);
        character.SendChatMessage("That construction cannot be placed in your house.");
    }

    private static void PublishConstruction(ICharacter character, Visit active, PlayerOwnedHouseAction action, PlayerOwnedHousePlan next,
        HouseRoomPosition selectedPosition, HouseScene.FurnitureSlot? slot, ConstructionFurnitureDefinition? furniture, IGameObject?[]? prepared)
    {
        active.Generation++;
        switch (action)
        {
            case BuildRoom or RemoveRoom:
                var removedRoom = action == RemoveRoom ? selectedPosition : (HouseRoomPosition?)null;
                active.Scene.RebuildRooms(next, removedRoom);
                if (removedRoom == HouseRoomGeometry.PositionOf(character.Location))
                    MoveToEntrance(character, active);
                character.UpdateMap(true);
                break;
            case BuildFurniture or UpgradeFurniture or InstallFlatpack:
                slot!.Place(furniture!, prepared!);
                break;
            case RemoveFurniture:
                slot!.Remove();
                break;
        }
    }

    private static void CloseVisit(ICharacter character, Visit visit)
    {
        visit.Leaving = true;
        character.Movement.Teleport(Teleport.Create(ReturnTile));
    }

    private bool TryPerformConstruction(ICharacter character, PlayerOwnedHouseAction action,
        ConstructionFurnitureDefinition? furniture, ConstructionRoomDefinition? room) => action switch
        {
            BuildRoom => construction.TryBuildRoom(character, room!),
            BuildFurniture or UpgradeFurniture => construction.TrySpendFurnitureMaterials(character, furniture!),
            InstallFlatpack => construction.TryInstallFlatpack(character, furniture!),
            RemoveRoom or RemoveFurniture => true,
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown construction mutation.")
        };

    private async Task SaveChangeAsync(ICharacter character, CancellationToken token)
    {
        var committed = snapshots.WaitForNextCommitAsync(character.MasterId, character.Session.SessionGeneration);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var snapshot = scope.ServiceProvider.GetRequiredService<ICharacterDehydrationService>().Dehydrate(character) with
            {
                SnapshotRevision = snapshots.NextRevision(character.MasterId)
            };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            await scope.ServiceProvider.GetRequiredService<ICharacterPersistenceService>()
                .PersistAsync(character.MasterId, snapshot, force: true, timeout.Token);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Immediate housing snapshot handoff failed for {MasterId}; the normal snapshot path will retry", character.MasterId);
        }

        await committed.WaitAsync(token);
    }

    private async Task EnterAsync(ICharacter character, IGameObject target, bool buildingMode, CancellationToken token)
    {
        var plan = ((IPlayerOwnedHouseOwner)character).HousePlan!;
        if (!HouseScene.CanDisplay(plan, catalog))
        {
            character.SendChatMessage("This world can't open that house layout yet.");
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        int[] objectIds = [HouseScene.ExitPortal, .. catalog.Furniture.SelectMany(recipe => recipe.PlacedObjectIds())];
        var definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
            .FindGameObjectDefinitionsByIdsAsync(objectIds, token);
        if (!IsCurrent(character, target))
            return;
        if (!maps.TryCreateDimension(out var dimension))
        {
            character.SendChatMessage("No house instances are available right now. Please try again shortly.");
            return;
        }

        var destination = Location.Create(15360, 15360, 0, dimension.Id);
        IMapRegion? region = null;
        try
        {
            var result = await maps.CreateMappedRegionAsync(dimension, destination,
                HouseScene.Mappings(plan, catalog), token);
            region = result.Region;
            var scene = new HouseScene(region, result.Templates, definitions, catalog, objects);
            if (!IsCurrent(character, target) || !scene.IsConnected(plan))
                return;

            scene.Load(plan);
            var visit = new Visit(dimension, scene, buildingMode);

            _visits.Add(character, visit);
            visit.WalkHandler = character.RegisterEventHandler(new EventHappened<WalkAllowEvent>(walk =>
            {
                if (!_visits.TryGetValue(character, out var current) || !ReferenceEquals(current, visit))
                    return false;
                return visit.Leaving || !scene.ContainsRoom(walk.TargetLocation);
            }));
            visit.LocationHandler = character.RegisterEventHandler(new EventHappened<CreatureLocationChangedEvent>(change =>
            {
                if (change.OldLocation?.Dimension == dimension.Id && character.Location.Dimension != dimension.Id)
                    Release(character);
                return false;
            }));
            visit.DestroyHandler = character.RegisterEventHandler(new EventHappened<CreatureDestroyedEvent>(_ =>
            {
                Release(character);
                return false;
            }));
            MoveToEntrance(character, visit);
            region = null;
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogError(exception, "Could not project the house for {MasterId}", character.MasterId);
            character.SendChatMessage("This world can't open that house layout right now.");
        }
        finally
        {
            if (region is not null)
            {
                Release(character);
                maps.DiscardDynamicRegion(destination, region);
            }
            maps.TryRemoveEmptyDimension(dimension);
        }
    }

    private bool CanRemove(PlayerOwnedHousePlan plan, HouseRoomPlacement room, ICharacter character, Visit visit) =>
        room.Position != plan.Entrance && room.Position != HouseRoomGeometry.PositionOf(character.Location) &&
        visit.Scene.IsConnected(plan with { Rooms = plan.Rooms.Remove(room) });

    private ConstructionRoomDefinition Room(string key) => catalog.Rooms.Single(room => room.Key == key);

    private static PlayerOwnedHousePlan ChangeFurniture(PlayerOwnedHousePlan plan, HouseScene.FurnitureSlot slot, ConstructionFurnitureDefinition? recipe)
    {
        var room = plan.Rooms.Single(room => room.Position == slot.Position);
        var furnishings = room.Furnishings.RemoveAll(furnishing => furnishing.HotspotKey == slot.Definition.Key);
        if (recipe is not null)
            furnishings = furnishings.Add(new HouseFurnishing(slot.Definition.Key, recipe.Key));
        return plan with { Rooms = plan.Rooms.Replace(room, room with { Furnishings = furnishings }) };
    }

    private static void MoveToEntrance(ICharacter character, Visit visit)
    {
        var exit = visit.Scene.ExitLocation;
        character.Movement.Teleport(Teleport.Create(Location.Create(exit.X - 1, exit.Y, exit.Z, exit.Dimension)));
    }

    private sealed record Visit(IDimension Dimension, HouseScene Scene, bool BuildingMode)
    {
        public int Generation { get; set; }
        public bool Leaving { get; set; }
        public EventHappened? WalkHandler { get; set; }
        public EventHappened? LocationHandler { get; set; }
        public EventHappened? DestroyHandler { get; set; }
    }
}
