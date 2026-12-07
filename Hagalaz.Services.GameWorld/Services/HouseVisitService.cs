using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class HouseVisitService(MapRegionService maps, MapRegionBackgroundService regionCleanup, IGameObjectBuilder objects,
    IConstructionCatalog catalog, IConstructionSkillService construction, ICharacterStore characters, CharacterLogoutState logouts,
    IServiceScopeFactory scopeFactory, CharacterSnapshotCommitter snapshots, ILogger<HouseVisitService> logger)
{
    private ILocation ReturnTile => Location.Create(catalog.HouseContent.ReturnPosition.X, catalog.HouseContent.ReturnPosition.Y,
        catalog.HouseContent.ReturnPosition.Z, catalog.HouseContent.ReturnPosition.Dimension);
    private readonly Dictionary<ICharacter, HouseVisit> _activeVisits = new(ReferenceEqualityComparer.Instance);

    internal bool HasActiveVisit(ICharacter character) => _activeVisits.ContainsKey(character);

    internal HouseVisit? FindActiveVisitForTarget(ICharacter character, IGameObject target)
    {
        if (!_activeVisits.TryGetValue(character, out var visit) || visit.Leaving ||
            visit.Scene.Region.BaseLocation.Dimension != target.Location.Dimension || visit.Scene.Region.Id != target.Location.RegionId ||
            !IsCurrentTarget(character, target))
            return null;

        return visit;
    }

    internal HouseVisit? FindBuildingVisitForTarget(ICharacter character, IGameObject target) =>
        FindActiveVisitForTarget(character, target) is { BuildingMode: true } visit ? visit : null;

    internal bool CanPerformPortalAction(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner,
        PlayerOwnedHouseAction action)
    {
        if (action is not (BuyHouse or Enter or EnterBuildingMode) || !construction.IsHousePortal(target) ||
            !IsCurrentTarget(character, target, 6))
            return false;

        return action == BuyHouse ? owner.HousePlan is { Entrance: null } : owner.HousePlan is { Entrance: not null };
    }

    internal bool CanPerformLeaveAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action) =>
        action == Leave && FindActiveVisitForTarget(character, target)?.Scene.IsExit(target) == true;

    internal PlayerOwnedHousePlan? FindPurchasePlan(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner) =>
        owner.HousePlan is { Entrance: null } plan && construction.IsHousePortal(target) && IsCurrentTarget(character, target, 6)
            ? plan
            : null;

    public bool IsInHouse(ICharacter character) =>
        _activeVisits.TryGetValue(character, out var visit) && !visit.Leaving && !logouts.IsPending(character) &&
        character.Location.Dimension == visit.Scene.Region.BaseLocation.Dimension && character.Location.RegionId == visit.Scene.Region.Id;

    public ILocation? SnapshotReturnTile(ICharacter character) =>
        _activeVisits.TryGetValue(character, out var visit) && character.Location.Dimension == visit.Scene.Region.BaseLocation.Dimension
            ? ReturnTile : null;

    public bool IsCurrentTarget(ICharacter character, IGameObject target, int maxDistance = 3) =>
        IsCurrentCharacter(character) &&
        character.Location.Dimension == target.Location.Dimension && character.Location.Z == target.Location.Z &&
        character.Location.WithinDistance(target.Location, maxDistance) &&
        maps.FindMapRegion(target.Location.RegionId, target.Location.Dimension) is { State: MapRegionState.Ready } region &&
        region.FindGameObjects(target.Location.RegionLocalX, target.Location.RegionLocalY, target.Location.Z).Any(obj => ReferenceEquals(obj, target));

    public bool IsCurrentCharacter(ICharacter character) =>
        ReferenceEquals(characters.FindByMasterId(character.MasterId), character) && !logouts.IsPending(character);

    public bool IsCurrent(HouseVisit visit) =>
        !visit.Leaving && _activeVisits.TryGetValue(visit.Owner, out var current) && ReferenceEquals(current, visit) &&
        maps.IsCurrentMapRegion(visit.Scene.Region.Id, visit.Scene.Region.BaseLocation.Dimension, visit.Scene.Region);

    internal async Task CommitPlanChangeAsync(HouseVisit visit, Action project, CancellationToken token)
    {
        var character = visit.Owner;
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (!IsCurrent(visit))
            return;

        try
        {
            visit.AdvanceGeneration();
            project();
        }
        catch (Exception exception)
        {
            CloseAfterProjectionFailure(visit, exception);
        }
    }

    internal async Task<bool> CanPurchaseHouseAsync(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner,
        PlayerOwnedHousePlan proposedPlan, CancellationToken token)
    {
        if (FindPurchasePlan(character, target, owner) is not { } currentPlan)
            return false;

        try
        {
            return await PrepareEntranceAsync(character, target, owner, currentPlan, proposedPlan, BuyHouse,
                [catalog.HouseContent.ExitPortalObjectId], token) is not null;
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            ReportUnbuildablePlan(character, exception);
            return false;
        }
    }

    public void Close(HouseVisit visit)
    {
        visit.BeginLeaving();
        visit.Owner.Movement.Teleport(Teleport.Create(ReturnTile));
    }

    internal void MoveToEntrance(ICharacter character, HouseVisit visit)
    {
        var exit = visit.Scene.ExitLocation;
        character.Movement.Teleport(Teleport.Create(Location.Create(exit.X - 1, exit.Y, exit.Z, exit.Dimension)));
    }

    internal void CloseAfterProjectionFailure(HouseVisit visit, Exception exception)
    {
        logger.LogError(exception, "House projection failed after saving construction for {MasterId}", visit.Owner.MasterId);
        Close(visit);
        visit.Owner.SendChatMessage("Your construction was saved. Re-enter your house to reload it.");
    }

    internal void ReportUnbuildablePlan(ICharacter character, Exception exception)
    {
        logger.LogWarning(exception, "Rejected unbuildable house plan for {MasterId}", character.MasterId);
        character.SendChatMessage("That construction cannot be placed in your house.");
    }

    private void Release(HouseVisit visit)
    {
        if (!_activeVisits.TryGetValue(visit.Owner, out var current) || !ReferenceEquals(current, visit))
            return;

        _activeVisits.Remove(visit.Owner);
        try
        {
            construction.RemoveHouseSupplies(visit.Owner);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not remove house supplies for {MasterId}", visit.Owner.MasterId);
        }
        finally
        {
            try
            {
                using (visit)
                {
                }
            }
            finally
            {
                regionCleanup.ReclaimWhenVacant(visit.Dimension);
            }
        }
    }

    private void RegisterHandlers(HouseVisit visit)
    {
        var owner = visit.Owner;
        visit.SetWalkHandler(owner.RegisterEventHandler(new EventHappened<WalkAllowEvent>(walk =>
        {
            if (!_activeVisits.TryGetValue(owner, out var current) || !ReferenceEquals(current, visit))
                return false;
            return visit.Leaving || !visit.Scene.ContainsRoom(walk.TargetLocation);
        })));
        visit.SetLocationHandler(owner.RegisterEventHandler(new EventHappened<CreatureLocationChangedEvent>(change =>
        {
            if (change.OldLocation?.Dimension == visit.Dimension.Id && owner.Location.Dimension != visit.Dimension.Id)
                Release(visit);
            return false;
        })));
        visit.SetDestroyHandler(owner.RegisterEventHandler(new EventHappened<CreatureDestroyedEvent>(_ =>
        {
            Release(visit);
            return false;
        })));
    }

    public async Task EnterAsync(ICharacter character, IGameObject target, bool buildingMode, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner)
            return;

        var action = buildingMode ? EnterBuildingMode : Enter;
        var assets = await PrepareEntryAssetsAsync(character, target, owner, plan, action, token);
        if (assets is null)
            return;
        if (!maps.TryCreateDimension(out var dimension))
        {
            character.SendChatMessage("No house instances are available right now. Please try again shortly.");
            return;
        }

        EnterPreparedHouse(character, target, owner, plan, action, buildingMode, assets, dimension, token);
    }

    private async Task<SceneAssets?> PrepareEntryAssetsAsync(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner,
        PlayerOwnedHousePlan plan, PlayerOwnedHouseAction action, CancellationToken token)
    {
        if (!CanPerformPortalAction(character, target, owner, action))
            return null;

        var objectIds = new[] { catalog.HouseContent.ExitPortalObjectId }.Concat(catalog.Furniture.SelectMany(recipe => recipe.PlacedObjectIds())).ToArray();
        try
        {
            return await PrepareEntranceAsync(character, target, owner, plan, plan, action, objectIds, token);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogError(exception, "Could not prepare the house for {MasterId}", character.MasterId);
            character.SendChatMessage("This world can't open that house layout right now.");
            return null;
        }
    }

    private void EnterPreparedHouse(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner, PlayerOwnedHousePlan plan,
        PlayerOwnedHouseAction action, bool buildingMode, SceneAssets assets, IDimension dimension, CancellationToken token)
    {
        var destination = Location.Create(15360, 15360, 0, dimension.Id);
        IMapRegion? region = null;
        try
        {
            region = maps.CreateMappedRegion(dimension, destination, assets.Mappings, assets.Templates, token);
            var scene = new HouseScene(region, assets.Templates, assets.Definitions, catalog, objects, assets.Topology);
            if (!CanPerformPortalAction(character, target, owner, action) || owner.HousePlan != plan)
                return;

            scene.Load(plan, assets.Projections);
            var visit = new HouseVisit(character, dimension, scene, buildingMode);
            _activeVisits.Add(character, visit);
            RegisterHandlers(visit);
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
                if (_activeVisits.TryGetValue(character, out var visit))
                    Release(visit);
                maps.DiscardDynamicRegion(destination, region);
            }
            maps.TryRemoveEmptyDimension(dimension);
        }
    }

    private async Task<SceneAssets> PrepareSceneAsync(PlayerOwnedHousePlan plan, IReadOnlyList<int> objectIds, CancellationToken token)
    {
        var projections = HouseScene.ResolveRooms(plan, catalog);
        var mappings = HouseScene.Mappings(plan, projections);
        var templates = await maps.LoadMappedRegionTemplatesAsync(mappings, token);
        IReadOnlyDictionary<int, IGameObjectDefinition> definitions;
        await using (var scope = scopeFactory.CreateAsyncScope())
            definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
                .FindGameObjectDefinitionsByIdsAsync(objectIds, token);

        token.ThrowIfCancellationRequested();
        var topology = new HouseRoomTopology(templates, catalog.HouseContent,
            projections.ToDictionary(pair => pair.Key, pair => pair.Value.Definition));
        HouseScene.ValidatePlan(plan, catalog, topology, templates, definitions, projections);
        return new SceneAssets(mappings, templates, definitions, projections, topology);
    }

    private async Task<SceneAssets?> PrepareEntranceAsync(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner,
        PlayerOwnedHousePlan expectedPlan, PlayerOwnedHousePlan scenePlan, PlayerOwnedHouseAction action,
        IReadOnlyList<int> objectIds, CancellationToken token)
    {
        var assets = await PrepareSceneAsync(scenePlan, objectIds, token);
        return !token.IsCancellationRequested && CanPerformPortalAction(character, target, owner, action) &&
            owner.HousePlan == expectedPlan ? assets : null;
    }

    private sealed record SceneAssets(MapRegionPartMapping[] Mappings, IReadOnlyDictionary<int, MapRegionTemplate> Templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> Definitions,
        Dictionary<HouseRoomPosition, HouseScene.RoomProjection> Projections, IHouseRoomTopology Topology);
}

internal sealed class HouseVisit(ICharacter owner, IDimension dimension, HouseScene scene, bool buildingMode) : IDisposable
{
    private EventHappened? _walkHandler;
    private EventHappened? _locationHandler;
    private EventHappened? _destroyHandler;

    public ICharacter Owner { get; } = owner;
    public IDimension Dimension { get; } = dimension;
    public HouseScene Scene { get; } = scene;
    public bool BuildingMode { get; } = buildingMode;
    public int Generation { get; private set; }
    public bool Leaving { get; private set; }

    internal void AdvanceGeneration() => Generation++;

    internal void BeginLeaving() => Leaving = true;

    internal void SetWalkHandler(EventHappened? handler) => _walkHandler = handler;

    internal void SetLocationHandler(EventHappened? handler) => _locationHandler = handler;

    internal void SetDestroyHandler(EventHappened? handler) => _destroyHandler = handler;

    public void Dispose()
    {
        BeginLeaving();
        if (_walkHandler is { } walkHandler)
            Owner.UnregisterEventHandler<WalkAllowEvent>(walkHandler);
        if (_locationHandler is { } locationHandler)
            Owner.UnregisterEventHandler<CreatureLocationChangedEvent>(locationHandler);
        if (_destroyHandler is { } destroyHandler)
            Owner.UnregisterEventHandler<CreatureDestroyedEvent>(destroyHandler);

        _walkHandler = null;
        _locationHandler = null;
        _destroyHandler = null;
    }
}
