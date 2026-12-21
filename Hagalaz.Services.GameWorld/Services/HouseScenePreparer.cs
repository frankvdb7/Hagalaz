using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Model.Maps.Regions;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class HouseScenePreparer(MapRegionService maps, IConstructionCatalog catalog, IServiceScopeFactory scopeFactory)
{
    internal ConstructionHouseContent HouseContent => catalog.HouseContent;

    internal async Task<PreparedHouseScene> PrepareAsync(PlayerOwnedHousePlan plan, CancellationToken token)
    {
        var projections = ResolveRooms(plan);
        var mappings = plan.Rooms.ToLookup(room => room.Position.Floor == HouseRoomGeometry.Basement,
            room => HouseRoomGeometry.Mapping(room, projections[room.Position].Definition));
        var templates = await maps.LoadMappedRegionTemplatesAsync(mappings.SelectMany(group => group).ToArray(), token);
        IReadOnlyDictionary<int, IGameObjectDefinition> definitions;
        await using (var scope = scopeFactory.CreateAsyncScope())
            definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
                .FindGameObjectDefinitionsByIdsAsync(catalog.Furniture.SelectMany(recipe => recipe.PlacedObjectIds(catalog.HouseContent.Features?.PortalDestinations))
                    .Append(catalog.HouseContent.ExitPortalObjectId), token);

        token.ThrowIfCancellationRequested();
        _ = definitions[catalog.HouseContent.ExitPortalObjectId];
        var topology = new HouseRoomTopology(templates, catalog,
            projections.ToDictionary(pair => pair.Key, pair => pair.Value.Definition));
        ValidatePlan(plan, topology, templates, definitions, projections);
        return new PreparedHouseScene(new HouseSceneAssets(catalog.HouseContent, templates, definitions, topology), mappings[false].ToArray(), mappings[true].ToArray(), projections);
    }

    internal PreparedHouseRoom PrepareRoomPlacement(HouseSceneAssets assets, HouseRoomPlacement room)
    {
        var projection = ResolveRoom(room, isEntrance: false);
        var mapping = HouseRoomGeometry.Mapping(room, projection.Definition);
        ValidateRoomPlacement(room, false, projection, assets.Templates, assets.Definitions);
        return new PreparedHouseRoom(mapping, projection);
    }

    private Dictionary<HouseRoomPosition, RoomProjection> ResolveRooms(PlayerOwnedHousePlan plan)
    {
        if (plan.Version != PlayerOwnedHousePlan.CurrentVersion || plan.Entrance is not { Floor: 0 } entrance ||
            !plan.Rooms.Any(room => room.Position == entrance && new ConstructionRoomKey(room.RoomKey) == catalog.HouseContent.StarterRoomKey && room.Rotation == 0) ||
            plan.Rooms.Any(room => !HouseRoomGeometry.SupportsFloor(new ConstructionRoomKey(room.RoomKey), room.Position.Floor)))
            throw new InvalidOperationException("The house plan cannot be projected.");

        return plan.Rooms.ToDictionary(room => room.Position, room => ResolveRoom(room, room.Position == entrance));
    }

    private void ValidatePlan(PlayerOwnedHousePlan plan, IHouseRoomTopology topology,
        IReadOnlyDictionary<int, MapRegionTemplate> templates, IReadOnlyDictionary<int, IGameObjectDefinition> definitions,
        IReadOnlyDictionary<HouseRoomPosition, RoomProjection> projections)
    {
        if (!topology.IsConnected(plan))
            throw new InvalidOperationException("The house plan cannot be projected.");
        foreach (var room in plan.Rooms)
        {
            var projection = projections[room.Position];
            if (room.Position.Floor == 1)
            {
                var below = plan.Rooms.SingleOrDefault(candidate => candidate.Position == (room.Position with { Floor = 0 }));
                if (below is null)
                    throw new InvalidOperationException("The upper hall needs a room below it.");
                var ground = projections[below.Position];
                if (projection.Staircase is { } upperStairs &&
                    (below.Rotation != room.Rotation || ground.Staircase is not { } stair ||
                     !HouseRoomGeometry.StaircasesMatch(stair, ground.StairsDescend, upperStairs, room.Position.Floor)))
                    throw new InvalidOperationException("The upper hall needs matching stairs in the hall below.");
            }

            var returnAccess = projection.Staircase ?? projection.Ladder;
            if (room.RoomKey == HouseRoomGeometry.DungeonStairs ||
                room.Position.Floor == HouseRoomGeometry.Basement && projection.Ladder is not null)
            {
                var ground = plan.Rooms.SingleOrDefault(candidate => candidate.Position == (room.Position with { Floor = 0 }));
                var access = ground is null ? null : projections[ground.Position];
                if (ground is null || ground.Rotation != room.Rotation || returnAccess is not { } basementStairs ||
                    access?.GroundAccess is not { } above ||
                    !HouseRoomGeometry.StaircasesMatch(above, access.StairsDescend, basementStairs, room.Position.Floor))
                    throw new InvalidOperationException("The dungeon stairs need matching access above them.");
            }

            ValidateRoomPlacement(room, room.Position == plan.Entrance, projection, templates, definitions);
        }
    }

    private void ValidateRoomPlacement(HouseRoomPlacement room, bool isEntrance, RoomProjection projection,
        IReadOnlyDictionary<int, MapRegionTemplate> templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> definitions)
    {
        var source = projection.Definition;
        var regionId = ((source.SourceX >> 3) << 8) | (source.SourceY >> 3);
        var markers = templates[regionId].GetSourceObjects(HouseRoomGeometry.MapPlane(room.Position.Floor), source.SourceX & 7, source.SourceY & 7);
        if (isEntrance && markers.Count(marker => marker.Id == catalog.HouseContent.GardenCentrepieceObjectId) != 1)
            throw new InvalidOperationException("The house entrance template must contain one centrepiece.");

        foreach (var placement in projection.Hotspots)
        {
            var hotspot = placement.Hotspot;
            var roomMarkers = markers.Where(marker => hotspot.MatchesMarker(marker.Id)).ToArray();
            if (!hotspot.HasAllMarkers(roomMarkers.Select(marker => marker.Id)) ||
                roomMarkers.Any(marker => !FitsMappedRoom(marker, room.Rotation)))
                throw new InvalidOperationException($"Room template '{room.RoomKey}' is missing pieces of hotspot '{hotspot.Key}'.");

            if (placement.Recipe is not { } recipe)
                continue;

            foreach (var id in roomMarkers.Select(marker => recipe.PlacedObjectIdFor(hotspot, marker.Id, room.Position.Floor, placement.Descends, placement.Portal)).Where(id => id > 0))
                _ = definitions[id];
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

    private RoomProjection ResolveRoom(HouseRoomPlacement room, bool isEntrance)
    {
        var definition = catalog.Rooms.SingleOrDefault(recipe => recipe.Key == new ConstructionRoomKey(room.RoomKey));
        if (definition is null)
            throw new InvalidOperationException($"Room '{room.RoomKey}' contains an invalid furniture placement.");

        var hotspots = new List<HotspotProjection>();
        foreach (var hotspot in catalog.Hotspots.Where(candidate => candidate.RoomKey == definition.Key))
        {
            if (isEntrance && hotspot.MatchesMarker(catalog.HouseContent.GardenCentrepieceObjectId))
                continue;

            var furnishing = room.Furnishings.SingleOrDefault(placed => placed.HotspotKey == hotspot.Key);
            var recipe = furnishing?.RecipeKey is { } recipeKey ? catalog.Furniture.SingleOrDefault(candidate =>
                candidate.Key == new ConstructionFurnitureKey(recipeKey)) : null;
            var portal = furnishing?.Portal is { } configured ? catalog.HouseContent.FindPortalDestination(configured.DestinationKey) : null;
            var stored = furnishing?.StoredItemIds ?? ImmutableArray<int>.Empty;
            if (furnishing is not null &&
                (furnishing.Portal is not null && (hotspot.FurnitureGroup != ConstructionFurnitureGroup.PortalFrame || portal is null) ||
                 (furnishing.RecipeKey is null ? portal is null || !stored.IsEmpty : recipe?.FitsHotspot(hotspot) != true) ||
                 (!stored.IsEmpty && (recipe is null || recipe.Content.StorageCapacity <= 0 || stored.Length > recipe.Content.StorageCapacity ||
                     stored.Any(id => id <= 0) || stored.Distinct().Count() != stored.Length))))
                throw new InvalidOperationException($"Room '{room.RoomKey}' contains an invalid furniture placement.");
            var mappedHotspot = room.Position.Floor == 1 && hotspot.FurnitureGroup == ConstructionFurnitureGroup.HallStairsOrRug
                ? hotspot with { AdditionalMarkerIds = hotspot.AdditionalMarkerIds.Select(id => id + 1).ToImmutableArray() }
                : room.Position.Floor == 1 && hotspot.FurnitureGroup.Value == "ChapelWindow"
                    ? hotspot with { PrimaryMarkerId = hotspot.PrimaryMarkerId - 2 }
                    : hotspot;
            var descends = furnishing?.Descends == true;
            if (descends && (recipe is null || !HouseRoomGeometry.CanBuildDescending(recipe, room.Position.Floor)))
                throw new InvalidOperationException($"Room '{room.RoomKey}' contains a stair in an invalid direction.");
            hotspots.Add(new HotspotProjection(mappedHotspot, recipe, descends, portal, stored));
        }

        if (room.Furnishings.Any(furnishing => hotspots.All(placement => placement.Hotspot.Key != furnishing.HotspotKey)))
            throw new InvalidOperationException($"Room '{room.RoomKey}' contains an invalid furniture placement.");

        return new RoomProjection(HouseRoomGeometry.TemplateFor(definition, room.Position.Floor), hotspots);
    }

    internal sealed record RoomProjection(ConstructionRoomDefinition Definition, IReadOnlyList<HotspotProjection> Hotspots)
    {
        internal ConstructionFurnitureDefinition? Staircase =>
            Hotspots.Select(hotspot => hotspot.Recipe).SingleOrDefault(recipe => recipe?.Content.DownstairsObjectId > 0);

        internal ConstructionFurnitureDefinition? GroundAccess =>
            Hotspots.Select(hotspot => hotspot.Recipe).SingleOrDefault(recipe => recipe?.Content.IsDungeonEntrance == true) ?? Staircase ?? Ladder;

        internal ConstructionFurnitureDefinition? Ladder =>
            Hotspots.Select(hotspot => hotspot.Recipe).SingleOrDefault(recipe => recipe?.Content.OublietteLadderObjectId > 0);

        internal bool StairsDescend => Hotspots.Any(hotspot => hotspot.Descends);
    }

    internal sealed record HotspotProjection(ConstructionHotspotDefinition Hotspot, ConstructionFurnitureDefinition? Recipe, bool Descends,
        HousePortalDestination? Portal, ImmutableArray<int> StoredItemIds);
}

internal sealed record HouseSceneAssets(ConstructionHouseContent HouseContent, IReadOnlyDictionary<int, MapRegionTemplate> Templates,
    IReadOnlyDictionary<int, IGameObjectDefinition> Definitions, IHouseRoomTopology Topology);

internal sealed record PreparedHouseScene(HouseSceneAssets Assets, MapRegionPartMapping[] Mappings, MapRegionPartMapping[] BasementMappings,
    IReadOnlyDictionary<HouseRoomPosition, HouseScenePreparer.RoomProjection> Projections);

internal sealed record PreparedHouseRoom(MapRegionPartMapping Mapping, HouseScenePreparer.RoomProjection Projection);
