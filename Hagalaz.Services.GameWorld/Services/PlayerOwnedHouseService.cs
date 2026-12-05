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
using Hagalaz.Services.GameWorld.Model.Maps.Regions;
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
    private const int EntrancePortal = 15478, ExitPortal = 13405, GardenCentre = 15361;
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

        if (!_visits.TryGetValue(character, out var visit) || visit.Region.BaseLocation.Dimension != dimension ||
            visit.Region.Id != target.Location.RegionId || visit.Leaving)
            return false;

        if (action == Leave)
            return ReferenceEquals(target, visit.Exit);

        if (pending || (!visit.BuildingMode && action != MakeFlatpack))
            return false;

        if (action == RemoveRoom)
            return ReferenceEquals(target, visit.Exit);

        if (action == BuildRoom)
        {
            var position = RoomPositionOf(target.Location);
            return HouseRoomGeometry.IsDoor(target.Id, target.ShapeType) && visit.Rooms.Contains(position) &&
                !visit.Rooms.Contains(HouseRoomGeometry.Adjacent(position, target.Rotation));
        }

        var (slot, isPlaced) = FindFurnitureTarget(visit, target);
        if (slot is null)
            return false;

        return action switch
        {
            MakeFlatpack => isPlaced && catalog.Furniture.Any(recipe => recipe.ObjectId == target.Id && recipe.FlatpackLevelLimit > 0),
            UpgradeFurniture => isPlaced && FurnitureChoices(plan, slot).Any(),
            RemoveFurniture => isPlaced,
            BuildFurniture or InstallFlatpack => !isPlaced,
            _ => false
        };
    }

    public IReadOnlyList<int> FindFurnitureProducts(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action is not (BuildFurniture or UpgradeFurniture or MakeFlatpack) || !CanPerformAction(character, target, action) ||
            character is not IPlayerOwnedHouseOwner { HousePlan: { } plan })
            return [];

        var visit = _visits[character];
        var recipes = action == MakeFlatpack ? FlatpackProducts(target) : FurnitureChoices(plan, FindFurnitureTarget(visit, target).Slot!);
        return recipes.Select(recipe => recipe.PreviewItemId).ToArray();
    }

    private IEnumerable<ConstructionFurnitureDefinition> FlatpackProducts(IGameObject workbench)
    {
        var limit = catalog.Furniture.Single(recipe => recipe.ObjectId == workbench.Id).FlatpackLevelLimit;
        return catalog.Furniture.Where(recipe => recipe.FlatpackItemId != 0 && recipe.RequiredLevel <= limit);
    }

    private IEnumerable<ConstructionFurnitureDefinition> FurnitureChoices(PlayerOwnedHousePlan plan, FurnitureSlot slot)
    {
        var room = plan.Rooms.Single(room => room.Position == slot.Position);
        var installed = room.Furnishings.FirstOrDefault(entry => entry.HotspotKey == slot.Definition.Key);
        return catalog.Furniture.Where(recipe => recipe.HotspotGroup == slot.Definition.FurnitureGroup && recipe.PredecessorKey == installed?.RecipeKey);
    }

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

        var position = RoomPositionOf(target.Location);
        var destination = HouseRoomGeometry.Adjacent(position, target.Rotation);
        if (destination.Floor != 0 || !construction.CanAddRoom(character, destination.X, destination.Y, plan.Rooms.Length))
            return [];

        var source = plan.Rooms.Single(room => room.Position == position);
        var sourceTemplate = (Room(source.RoomKey), (int)source.Rotation);
        return catalog.Rooms.SelectMany(recipe => Enumerable.Range(0, 4)
                .Where(rotation => HouseRoomGeometry.Connects(sourceTemplate, (recipe, rotation), target.Rotation, visit.Templates))
                .Select(rotation => new HouseRoomOption(recipe.Key, destination.X, destination.Y, rotation, visit.Generation)))
            .ToArray();
    }

    public bool IsInHouse(ICharacter character) =>
        _visits.TryGetValue(character, out var visit) && !visit.Leaving && !logouts.IsPending(character) &&
        character.Location.Dimension == visit.Region.BaseLocation.Dimension && character.Location.RegionId == visit.Region.Id;

    public ConstructionFurnitureDefinition? FindInstalledFurniture(ICharacter character, IGameObject target)
    {
        if (!IsInHouse(character) || !IsCurrent(character, target))
            return null;

        var visit = _visits[character];
        if (!FindFurnitureTarget(visit, target).IsPlaced)
            return null;

        return catalog.Furniture.FirstOrDefault(recipe => recipe.ObjectId == target.Id || recipe.CompanionObjectId == target.Id ||
            recipe.RugCornerObjectId == target.Id);
    }

    internal ILocation? SnapshotReturnTile(ICharacter character) =>
        _visits.TryGetValue(character, out var visit) && character.Location.Dimension == visit.Region.BaseLocation.Dimension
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

            if (action == MakeFlatpack)
            {
                var product = FlatpackProducts(target).FirstOrDefault(recipe => recipe.PreviewItemId == previewItemId);
                if (product is null)
                    return;
                if (construction.TryMakeFlatpack(character, product))
                    await SaveChangeAsync(character, token);
                else
                    character.SendChatMessage("You don't meet the requirements to make that flatpack.");
                return;
            }

            var active = _visits[character];
            var plan = owner.HousePlan!;
            var slot = FindFurnitureTarget(active, target).Slot;
            ConstructionFurnitureDefinition? furniture = null;
            if (action is BuildFurniture or UpgradeFurniture or InstallFlatpack)
            {
                furniture = FurnitureChoices(plan, slot!).FirstOrDefault(recipe => action == InstallFlatpack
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
                ValidateConstructionPlan(next, active.Templates, active.Definitions);
                if (furniture is not null)
                    prepared = PrepareFurniture(active, slot!, furniture);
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
                !maps.IsCurrentMapRegion(active.Region.Id, active.Region.BaseLocation.Dimension, active.Region))
                return;

            try
            {
                PublishConstruction(character, active, action, next, selectedPosition, slot, prepared);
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
            var templates = await maps.LoadMappedRegionTemplatesAsync(Mappings(plan), token);
            IReadOnlyDictionary<int, IGameObjectDefinition> definitions;
            await using (var scope = scopeFactory.CreateAsyncScope())
                definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
                    .FindGameObjectDefinitionsByIdsAsync([ExitPortal], token);

            token.ThrowIfCancellationRequested();
            if (!IsCurrent(character, target))
                return;
            ValidateConstructionPlan(plan, templates, definitions);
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

    private void ValidateConstructionPlan(PlayerOwnedHousePlan plan, IReadOnlyDictionary<int, MapRegionTemplate> templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> definitions)
    {
        if (!CanDisplay(plan) || !HouseRoomGeometry.IsConnected(plan, catalog.Rooms, templates))
            throw new InvalidOperationException("The house plan cannot be projected.");
        ValidateTemplatePlacements(plan, templates, definitions);
    }

    private void ReportUnbuildablePlan(ICharacter character, Exception exception)
    {
        logger.LogWarning(exception, "Rejected unbuildable house plan for {MasterId}", character.MasterId);
        character.SendChatMessage("That construction cannot be placed in your house.");
    }

    private void PublishConstruction(ICharacter character, Visit active, PlayerOwnedHouseAction action, PlayerOwnedHousePlan next,
        HouseRoomPosition selectedPosition, FurnitureSlot? slot, IGameObject?[]? prepared)
    {
        active.Generation++;
        switch (action)
        {
            case BuildRoom:
            case RemoveRoom:
                foreach (var placed in active.FurnitureSlots.SelectMany(slot => slot.Placed))
                    active.Region.Remove(placed);
                active.Region.Remove(active.Exit!);
                if (action == RemoveRoom)
                    active.Region.DeleteBlockByIndex(selectedPosition.X, selectedPosition.Y, 0, active.Templates);
                active.Region.WriteBlocksByIndex(Mappings(next), active.Templates);
                Project(active, next);
                if (action == RemoveRoom && RoomPositionOf(character.Location) == selectedPosition)
                    MoveToEntrance(character, active);
                character.UpdateMap(true);
                break;
            case BuildFurniture:
            case UpgradeFurniture:
            case InstallFlatpack:
                PlaceFurniture(active, slot!, prepared!);
                break;
            case RemoveFurniture:
                foreach (var piece in slot!.Placed)
                    active.Region.Remove(piece);
                slot.Placed = [];
                foreach (var marker in slot.Markers)
                    active.Region.Add(marker);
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
        if (!CanDisplay(plan))
        {
            character.SendChatMessage("This world can't open that house layout yet.");
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        int[] objectIds = [ExitPortal, .. catalog.Furniture.SelectMany(recipe => recipe.PlacedObjectIds())];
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
                Mappings(plan), token);
            region = result.Region;
            if (!IsCurrent(character, target) || !HouseRoomGeometry.IsConnected(plan, catalog.Rooms, result.Templates))
                return;

            var visit = new Visit(dimension, region, result.Templates, definitions, buildingMode);
            ValidateTemplatePlacements(plan, visit.Templates, visit.Definitions);
            Project(visit, plan);

            _visits.Add(character, visit);
            visit.WalkHandler = character.RegisterEventHandler(new EventHappened<WalkAllowEvent>(walk =>
            {
                if (!_visits.TryGetValue(character, out var current) || !ReferenceEquals(current, visit))
                    return false;
                var location = walk.TargetLocation;
                return visit.Leaving || location.RegionId != visit.Region.Id || !visit.Rooms.Contains(RoomPositionOf(location));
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

    private bool CanDisplay(PlayerOwnedHousePlan plan) =>
        plan.Version == PlayerOwnedHousePlan.CurrentVersion && plan.Entrance is { Floor: 0 } entrance &&
        plan.Rooms.Any(room => room.Position == entrance && room.RoomKey == "Garden" && room.Rotation == 0) &&
        plan.Rooms.All(room => room.Position.Floor == 0 && catalog.Rooms.Any(recipe => recipe.Key == room.RoomKey) &&
            room.Furnishings.All(furnishing => furnishing.Portal is null &&
                catalog.Hotspots.Any(slot => slot.RoomKey == room.RoomKey && slot.Key == furnishing.HotspotKey &&
                    catalog.Furniture.Any(recipe => recipe.HotspotGroup == slot.FurnitureGroup && recipe.Key == furnishing.RecipeKey))));

    private bool CanRemove(PlayerOwnedHousePlan plan, HouseRoomPlacement room, ICharacter character, Visit visit) =>
        room.Position != plan.Entrance && room.Position != RoomPositionOf(character.Location) &&
        HouseRoomGeometry.IsConnected(plan with { Rooms = plan.Rooms.Remove(room) }, catalog.Rooms, visit.Templates);

    private ConstructionRoomDefinition Room(string key) => catalog.Rooms.Single(room => room.Key == key);

    private MapRegionPartMapping[] Mappings(PlayerOwnedHousePlan plan) =>
        plan.Rooms.Select(room => HouseRoomGeometry.Mapping(room, Room(room.RoomKey))).ToArray();

    private static HouseRoomPosition RoomPositionOf(ILocation tile) => new(tile.RegionLocalX >> 3, tile.RegionLocalY >> 3, tile.Z);

    private static (FurnitureSlot? Slot, bool IsPlaced) FindFurnitureTarget(Visit visit, IGameObject target)
    {
        foreach (var slot in visit.FurnitureSlots)
        {
            var placed = slot.Placed.Contains(target, ReferenceEqualityComparer.Instance);
            if (placed || slot.Markers.Contains(target, ReferenceEqualityComparer.Instance))
                return (slot, placed);
        }

        return default;
    }

    private void ValidateTemplatePlacements(PlayerOwnedHousePlan plan, IReadOnlyDictionary<int, MapRegionTemplate> templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> definitions)
    {
        _ = definitions[ExitPortal];
        foreach (var room in plan.Rooms)
        {
            var source = Room(room.RoomKey);
            var regionId = ((source.SourceX >> 3) << 8) | (source.SourceY >> 3);
            var markers = templates[regionId].GetSourceObjects(0, source.SourceX & 7, source.SourceY & 7);
            if (room.Position == plan.Entrance && markers.Count(marker => marker.Id == GardenCentre) != 1)
                throw new InvalidOperationException("The house entrance template must contain one centrepiece.");

            foreach (var hotspot in catalog.Hotspots.Where(slot => slot.RoomKey == room.RoomKey))
            {
                var roomMarkers = markers.Where(marker => hotspot.MatchesMarker(marker.Id)).ToArray();
                if (hotspot.MarkerIds().Except(roomMarkers.Select(marker => marker.Id)).Any() ||
                    roomMarkers.Any(marker => !FitsMappedRoom(marker, room.Rotation)))
                    throw new InvalidOperationException($"Room template '{room.RoomKey}' is missing pieces of hotspot '{hotspot.Key}'.");

                if (room.Furnishings.FirstOrDefault(furnishing => furnishing.HotspotKey == hotspot.Key) is not { } placed)
                    continue;

                var recipe = catalog.Furniture.Single(recipe => recipe.Key == placed.RecipeKey);
                foreach (var id in roomMarkers.Select(marker => ReplacementId(recipe, hotspot, marker.Id)).Where(id => id > 0))
                    _ = definitions[id];
            }
        }
    }

    private static bool FitsMappedRoom(MapRegionTemplateObject marker, int rotation)
    {
        var x = MapRegion.CalculateObjectRotationDelta(marker.Definition.SizeX, marker.Definition.SizeY, marker.Rotation,
            marker.LocalX & 7, marker.LocalY & 7, rotation, false);
        var y = MapRegion.CalculateObjectRotationDelta(marker.Definition.SizeX, marker.Definition.SizeY, marker.Rotation,
            marker.LocalX & 7, marker.LocalY & 7, rotation, true);
        return x is >= 0 and < 8 && y is >= 0 and < 8;
    }

    private void Project(Visit visit, PlayerOwnedHousePlan plan)
    {
        var entrance = plan.Entrance!.Value;
        var region = visit.Region;
        visit.Rooms.Clear();
        visit.FurnitureSlots.Clear();
        var byPosition = plan.Rooms.ToDictionary(room => room.Position);
        visit.Rooms.UnionWith(byPosition.Keys);

        var centre = FindInRoom(region, entrance, GardenCentre);
        visit.Exit = BuildReplacement(centre, ExitPortal, visit.Definitions[ExitPortal]);
        region.Add(visit.Exit);
        foreach (var room in plan.Rooms)
        {
            for (var side = 1; side <= 2; side++)
            {
                var destination = HouseRoomGeometry.Adjacent(room.Position, side);
                if (byPosition.TryGetValue(destination, out var neighbor) &&
                    HouseRoomGeometry.Connects((Room(room.RoomKey), room.Rotation), (Room(neighbor.RoomKey), neighbor.Rotation), side, visit.Templates))
                {
                    ClearDoorway(region, room.Position, side);
                    ClearDoorway(region, destination, HouseRoomGeometry.OppositeSide(side));
                }
            }

            var roomObjects = region.GetRegionPartByLocalPart(room.Position.X, room.Position.Y, 0).FindAllGameObjects();
            foreach (var hotspot in catalog.Hotspots.Where(slot => slot.RoomKey == room.RoomKey))
            {
                var markers = roomObjects.Where(obj => hotspot.MatchesMarker(obj.Id)).ToArray();
                if (hotspot.MarkerIds().Except(markers.Select(marker => marker.Id)).Any())
                    throw new InvalidOperationException($"Room template '{room.RoomKey}' is missing pieces of hotspot '{hotspot.Key}'.");
                var slot = new FurnitureSlot(room.Position, hotspot, markers);
                visit.FurnitureSlots.Add(slot);
                if (room.Furnishings.FirstOrDefault(furnishing => furnishing.HotspotKey == hotspot.Key) is not { } furnishing)
                    continue;

                var recipe = catalog.Furniture.Single(recipe => recipe.Key == furnishing.RecipeKey);
                PlaceFurniture(visit, slot, PrepareFurniture(visit, slot, recipe));
            }
        }
    }

    private static int ReplacementId(ConstructionFurnitureDefinition recipe, ConstructionHotspotDefinition hotspot, int marker) =>
        marker == hotspot.CornerMarkerId ? recipe.RugCornerObjectId :
        marker == hotspot.PrimaryMarkerId ? recipe.ObjectId : recipe.CompanionObjectId;

    private IGameObject?[] PrepareFurniture(Visit visit, FurnitureSlot slot, ConstructionFurnitureDefinition recipe)
    {
        return slot.Markers.Select(marker =>
        {
            var id = ReplacementId(recipe, slot.Definition, marker.Id);
            return id == 0 ? null : BuildReplacement(marker, id, visit.Definitions[id]);
        }).ToArray();
    }

    private static void PlaceFurniture(Visit visit, FurnitureSlot slot, IGameObject?[] replacements)
    {
        var pieces = new List<IGameObject>(slot.Markers.Length);
        for (var index = 0; index < slot.Markers.Length; index++)
        {
            if (replacements[index] is not { } piece)
            {
                visit.Region.Remove(slot.Markers[index]);
                continue;
            }

            visit.Region.Add(piece);
            if (!visit.Region.FindGameObjects(piece.Location.RegionLocalX, piece.Location.RegionLocalY, piece.Location.Z)
                .Any(candidate => ReferenceEquals(candidate, piece)))
                throw new InvalidOperationException($"House furniture {piece.Id} could not be placed.");
            pieces.Add(piece);
        }

        slot.Placed = pieces;
    }

    private static PlayerOwnedHousePlan ChangeFurniture(PlayerOwnedHousePlan plan, FurnitureSlot slot, ConstructionFurnitureDefinition? recipe)
    {
        var room = plan.Rooms.Single(room => room.Position == slot.Position);
        var furnishings = room.Furnishings.RemoveAll(furnishing => furnishing.HotspotKey == slot.Definition.Key);
        if (recipe is not null)
            furnishings = furnishings.Add(new HouseFurnishing(slot.Definition.Key, recipe.Key));
        return plan with { Rooms = plan.Rooms.Replace(room, room with { Furnishings = furnishings }) };
    }

    private IGameObject BuildReplacement(IGameObject original, int id, IGameObjectDefinition definition) =>
        objects.Create().WithId(id).WithLocation(original.Location).WithRotation(original.Rotation).WithShape(original.ShapeType)
            .WithDefinition(definition).Build();

    private static IGameObject FindInRoom(IMapRegion region, HouseRoomPosition position, int id) =>
        region.GetRegionPartByLocalPart(position.X, position.Y, 0).FindAllGameObjects().Single(obj => obj.Id == id);

    private static void ClearDoorway(IMapRegion region, HouseRoomPosition position, int side)
    {
        for (var half = 0; half < 2; half++)
        {
            var (x, y) = HouseRoomGeometry.DoorPosition(position, side, half);
            foreach (var door in region.FindGameObjects(x, y, 0).Where(obj => obj.Rotation == side && HouseRoomGeometry.IsDoor(obj.Id, obj.ShapeType)).ToArray())
                region.Remove(door);
        }
    }

    private static void MoveToEntrance(ICharacter character, Visit visit)
    {
        var exit = visit.Exit!.Location;
        character.Movement.Teleport(Teleport.Create(Location.Create(exit.X - 1, exit.Y, exit.Z, exit.Dimension)));
    }

    private sealed record FurnitureSlot(HouseRoomPosition Position, ConstructionHotspotDefinition Definition, IGameObject[] Markers)
    {
        public IReadOnlyList<IGameObject> Placed { get; set; } = [];
    }

    private sealed record Visit(IDimension Dimension, IMapRegion Region, IReadOnlyDictionary<int, MapRegionTemplate> Templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> Definitions, bool BuildingMode)
    {
        public List<FurnitureSlot> FurnitureSlots { get; } = [];
        public HashSet<HouseRoomPosition> Rooms { get; } = new();
        public IGameObject? Exit { get; set; }
        public int Generation { get; set; }
        public bool Leaving { get; set; }
        public EventHappened? WalkHandler { get; set; }
        public EventHappened? LocationHandler { get; set; }
        public EventHappened? DestroyHandler { get; set; }
    }
}
