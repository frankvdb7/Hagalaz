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
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class HouseVisitService(MapRegionService maps, MapRegionBackgroundService regionCleanup, IGameObjectBuilder objects,
    IConstructionCatalog catalog, ICharacterStore characters, CharacterLogoutState logouts, IServiceScopeFactory scopeFactory,
    ILogger<HouseVisitService> logger)
{
    private const int EntrancePortal = 15478;
    private static readonly ILocation ReturnTile = Location.Create(2953, 3224, 0);
    private readonly Dictionary<ICharacter, HouseVisit> _activeVisits = new(ReferenceEqualityComparer.Instance);

    public bool TryGetValue(ICharacter character, out HouseVisit visit) => _activeVisits.TryGetValue(character, out visit!);

    public HouseVisit Get(ICharacter character) => _activeVisits[character];

    public bool Contains(ICharacter character) => _activeVisits.ContainsKey(character);

    public bool IsInHouse(ICharacter character) =>
        _activeVisits.TryGetValue(character, out var visit) && !visit.Leaving && !logouts.IsPending(character) &&
        character.Location.Dimension == visit.Scene.Region.BaseLocation.Dimension && character.Location.RegionId == visit.Scene.Region.Id;

    public ILocation? SnapshotReturnTile(ICharacter character) =>
        _activeVisits.TryGetValue(character, out var visit) && character.Location.Dimension == visit.Scene.Region.BaseLocation.Dimension
            ? ReturnTile : null;

    public bool IsCurrentTarget(ICharacter character, IGameObject target) =>
        ReferenceEquals(characters.FindByMasterId(character.MasterId), character) && !logouts.IsPending(character) &&
        character.Location.Dimension == target.Location.Dimension && character.Location.Z == target.Location.Z &&
        character.Location.WithinDistance(target.Location, target.Id == EntrancePortal ? 6 : 3) &&
        maps.FindMapRegion(target.Location.RegionId, target.Location.Dimension) is { State: MapRegionState.Ready } region &&
        region.FindGameObjects(target.Location.RegionLocalX, target.Location.RegionLocalY, target.Location.Z).Any(obj => ReferenceEquals(obj, target));

    public bool IsCurrentCharacter(ICharacter character) =>
        ReferenceEquals(characters.FindByMasterId(character.MasterId), character) && !logouts.IsPending(character);

    public bool IsCurrent(HouseVisit visit) =>
        !visit.Leaving && _activeVisits.TryGetValue(visit.Owner, out var current) && ReferenceEquals(current, visit) &&
        maps.IsCurrentMapRegion(visit.Scene.Region.Id, visit.Scene.Region.BaseLocation.Dimension, visit.Scene.Region);

    public void Close(HouseVisit visit)
    {
        visit.Leaving = true;
        visit.Owner.Movement.Teleport(Teleport.Create(ReturnTile));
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
        if (!IsCurrentTarget(character, target))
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
            var result = await maps.CreateMappedRegionAsync(dimension, destination, HouseScene.Mappings(plan, catalog), token);
            region = result.Region;
            var scene = new HouseScene(region, result.Templates, definitions, catalog, objects);
            if (!IsCurrentTarget(character, target) || !scene.IsConnected(plan))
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
