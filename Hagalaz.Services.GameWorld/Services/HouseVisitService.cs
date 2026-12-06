using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages.Model;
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
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class HouseVisitService(MapRegionService maps, MapRegionBackgroundService regionCleanup, IGameObjectBuilder objects,
    IConstructionCatalog catalog, ICharacterStore characters, CharacterLogoutState logouts, CharacterSnapshotCommitter snapshots,
    IServiceScopeFactory scopeFactory, ILogger<HouseVisitService> logger)
{
    internal const int EntrancePortalId = 15478;
    private static readonly ILocation ReturnTile = Location.Create(2953, 3224, 0);
    private readonly Dictionary<ICharacter, HouseVisit> _activeVisits = new(ReferenceEqualityComparer.Instance);

    internal bool HasActiveVisit(ICharacter character) => _activeVisits.ContainsKey(character);

    internal HouseVisit? FindActiveVisitForTarget(ICharacter character, IGameObject target)
    {
        if (!IsCurrentTarget(character, target) || !_activeVisits.TryGetValue(character, out var visit) || visit.Leaving ||
            visit.Scene.Region.BaseLocation.Dimension != target.Location.Dimension || visit.Scene.Region.Id != target.Location.RegionId)
            return null;

        return visit;
    }

    internal HouseVisit? FindBuildingVisitForTarget(ICharacter character, IGameObject target, bool pending) =>
        !pending && FindActiveVisitForTarget(character, target) is { BuildingMode: true } visit ? visit : null;

    internal bool ValidatePlanChange(ICharacter character, HouseVisit visit, PlayerOwnedHousePlan plan, CancellationToken token)
    {
        try
        {
            visit.Scene.ValidatePlan(plan);
            return true;
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            ReportUnbuildablePlan(character, exception);
            return false;
        }
    }

    internal async Task<bool> WaitForPlanCommitAsync(ICharacter character, HouseVisit visit, CancellationToken token)
    {
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        return IsCurrent(visit);
    }

    internal bool CanPerformPortalAction(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner,
        PlayerOwnedHouseAction action, bool pending)
    {
        if (pending || action is not (BuyHouse or Enter or EnterBuildingMode) || !IsCurrentTarget(character, target) ||
            target.Id != EntrancePortalId || (target.Location.X, target.Location.Y, target.Location.Z, target.Location.Dimension) != (2951, 3222, 0, 0))
            return false;

        var availableAction = owner.HousePlan?.Entrance is null ? BuyHouse : Enter;
        return (action == EnterBuildingMode ? Enter : action) == availableAction;
    }

    internal bool CanPerformLeaveAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action) =>
        action == Leave && FindActiveVisitForTarget(character, target)?.Scene.IsExit(target) == true;

    public bool IsInHouse(ICharacter character) =>
        _activeVisits.TryGetValue(character, out var visit) && !visit.Leaving && !logouts.IsPending(character) &&
        character.Location.Dimension == visit.Scene.Region.BaseLocation.Dimension && character.Location.RegionId == visit.Scene.Region.Id;

    public ILocation? SnapshotReturnTile(ICharacter character) =>
        _activeVisits.TryGetValue(character, out var visit) && character.Location.Dimension == visit.Scene.Region.BaseLocation.Dimension
            ? ReturnTile : null;

    public bool IsCurrentTarget(ICharacter character, IGameObject target) =>
        ReferenceEquals(characters.FindByMasterId(character.MasterId), character) && !logouts.IsPending(character) &&
        character.Location.Dimension == target.Location.Dimension && character.Location.Z == target.Location.Z &&
        character.Location.WithinDistance(target.Location, target.Id == EntrancePortalId ? 6 : 3) &&
        maps.FindMapRegion(target.Location.RegionId, target.Location.Dimension) is { State: MapRegionState.Ready } region &&
        region.FindGameObjects(target.Location.RegionLocalX, target.Location.RegionLocalY, target.Location.Z).Any(obj => ReferenceEquals(obj, target));

    public bool IsCurrentCharacter(ICharacter character) =>
        ReferenceEquals(characters.FindByMasterId(character.MasterId), character) && !logouts.IsPending(character);

    public bool IsCurrent(HouseVisit visit) =>
        !visit.Leaving && _activeVisits.TryGetValue(visit.Owner, out var current) && ReferenceEquals(current, visit) &&
        maps.IsCurrentMapRegion(visit.Scene.Region.Id, visit.Scene.Region.BaseLocation.Dimension, visit.Scene.Region);

    internal async Task<bool> CanPurchaseHouseAsync(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner,
        CancellationToken token)
    {
        if (owner.HousePlan is not { Entrance: null } currentPlan)
            return false;

        try
        {
            return await PrepareEntranceAsync(character, target, owner, currentPlan, PlayerOwnedHousePlan.Starter, BuyHouse,
                [HouseScene.ExitPortal], token) is not null;
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            ReportUnbuildablePlan(character, exception);
            return false;
        }
    }

    public void Close(HouseVisit visit)
    {
        visit.Leaving = true;
        visit.Owner.Movement.Teleport(Teleport.Create(ReturnTile));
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

    public void Release(ICharacter character)
    {
        if (!_activeVisits.Remove(character, out var visit))
            return;

        regionCleanup.ReclaimWhenVacant(visit.Dimension);
        var supplies = character.Inventory.Items.Where(item => item?.ItemScript is IHouseSupplyItemScript).ToArray();
        foreach (var item in supplies)
            character.Inventory.TryRemoveItemExact(item!, character.Inventory.Items.GetInstanceSlot(item!));

        if (visit.WalkHandler is { } walkHandler)
            character.UnregisterEventHandler<WalkAllowEvent>(walkHandler);
        if (visit.LocationHandler is { } locationHandler)
            character.UnregisterEventHandler<CreatureLocationChangedEvent>(locationHandler);
        if (visit.DestroyHandler is { } destroyHandler)
            character.UnregisterEventHandler<CreatureDestroyedEvent>(destroyHandler);
    }

    public async Task EnterAsync(ICharacter character, IGameObject target, bool buildingMode, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner)
            return;

        var action = buildingMode ? EnterBuildingMode : Enter;
        if (!CanPerformPortalAction(character, target, owner, action, pending: false))
            return;

        if (!HouseScene.CanDisplay(plan, catalog))
        {
            character.SendChatMessage("This world can't open that house layout yet.");
            return;
        }

        var objectIds = new[] { HouseScene.ExitPortal }.Concat(catalog.Furniture.SelectMany(recipe => recipe.PlacedObjectIds())).ToArray();
        var assets = await PrepareEntranceAsync(character, target, owner, plan, plan, action, objectIds, token);
        if (assets is null)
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
            var result = await maps.CreateMappedRegionAsync(dimension, destination, HouseScene.Mappings(plan, catalog), assets.Templates, token);
            region = result.Region;
            var scene = new HouseScene(region, assets.Templates, assets.Definitions, catalog, objects);
            if (!CanPerformPortalAction(character, target, owner, action, pending: false) || owner.HousePlan != plan || !scene.IsConnected(plan))
                return;

            scene.Load(plan);
            var visit = new HouseVisit(character, dimension, scene, buildingMode);
            _activeVisits.Add(character, visit);
            visit.WalkHandler = character.RegisterEventHandler(new EventHappened<WalkAllowEvent>(walk =>
            {
                if (!_activeVisits.TryGetValue(character, out var current) || !ReferenceEquals(current, visit))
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
            var exit = visit.Scene.ExitLocation;
            character.Movement.Teleport(Teleport.Create(Location.Create(exit.X - 1, exit.Y, exit.Z, exit.Dimension)));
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

    private async Task<SceneAssets> PrepareSceneAsync(PlayerOwnedHousePlan plan, IReadOnlyList<int> objectIds, CancellationToken token)
    {
        var mappings = HouseScene.Mappings(plan, catalog);
        var templates = await maps.LoadMappedRegionTemplatesAsync(mappings, token);
        IReadOnlyDictionary<int, IGameObjectDefinition> definitions;
        await using (var scope = scopeFactory.CreateAsyncScope())
            definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
                .FindGameObjectDefinitionsByIdsAsync(objectIds, token);

        token.ThrowIfCancellationRequested();
        HouseScene.ValidatePlan(plan, catalog, templates, definitions);
        return new SceneAssets(templates, definitions);
    }

    private async Task<SceneAssets?> PrepareEntranceAsync(ICharacter character, IGameObject target, IPlayerOwnedHouseOwner owner,
        PlayerOwnedHousePlan expectedPlan, PlayerOwnedHousePlan scenePlan, PlayerOwnedHouseAction action,
        IReadOnlyList<int> objectIds, CancellationToken token)
    {
        if (!CanPerformPortalAction(character, target, owner, action, pending: false))
            return null;

        var assets = await PrepareSceneAsync(scenePlan, objectIds, token);
        return !token.IsCancellationRequested && CanPerformPortalAction(character, target, owner, action, pending: false) &&
            owner.HousePlan == expectedPlan ? assets : null;
    }

    private sealed record SceneAssets(IReadOnlyDictionary<int, MapRegionTemplate> Templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> Definitions);
}

internal sealed class HouseVisit(ICharacter owner, IDimension dimension, HouseScene scene, bool buildingMode)
{
    public ICharacter Owner { get; } = owner;
    public IDimension Dimension { get; } = dimension;
    public HouseScene Scene { get; } = scene;
    public bool BuildingMode { get; } = buildingMode;
    public int Generation { get; set; }
    public bool Leaving { get; set; }
    public EventHappened? WalkHandler { get; set; }
    public EventHappened? LocationHandler { get; set; }
    public EventHappened? DestroyHandler { get; set; }
}
