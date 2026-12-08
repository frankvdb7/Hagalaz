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
        var mappings = plan.Rooms.Select(room => HouseRoomGeometry.Mapping(room, projections[room.Position].Definition)).ToArray();
        var templates = await maps.LoadMappedRegionTemplatesAsync(mappings, token);
        IReadOnlyDictionary<int, IGameObjectDefinition> definitions;
        await using (var scope = scopeFactory.CreateAsyncScope())
            definitions = await scope.ServiceProvider.GetRequiredService<IGameObjectService>()
                .FindGameObjectDefinitionsByIdsAsync(catalog.Furniture.SelectMany(recipe => recipe.PlacedObjectIds())
                    .Append(catalog.HouseContent.ExitPortalObjectId), token);

        token.ThrowIfCancellationRequested();
        _ = definitions[catalog.HouseContent.ExitPortalObjectId];
        var topology = new HouseRoomTopology(templates, catalog.HouseContent,
            projections.ToDictionary(pair => pair.Key, pair => pair.Value.Definition));
        ValidatePlan(plan, topology, templates, definitions, projections);
        return new PreparedHouseScene(new HouseSceneAssets(catalog.HouseContent, templates, definitions, topology), mappings, projections);
    }

    internal PreparedHouseRoom PrepareRoomPlacement(HouseSceneAssets assets, HouseRoomPlacement room)
    {
        var projection = ResolveRoom(room);
        var mapping = HouseRoomGeometry.Mapping(room, projection.Definition);
        ValidateRoomPlacement(room, false, projection, assets.Templates, assets.Definitions);
        return new PreparedHouseRoom(mapping, projection);
    }

    private Dictionary<HouseRoomPosition, RoomProjection> ResolveRooms(PlayerOwnedHousePlan plan)
    {
        if (plan.Version != PlayerOwnedHousePlan.CurrentVersion || plan.Entrance is not { Floor: 0 } entrance ||
            !plan.Rooms.Any(room => room.Position == entrance && new ConstructionRoomKey(room.RoomKey) == catalog.HouseContent.StarterRoomKey && room.Rotation == 0) ||
            plan.Rooms.Any(room => room.Position.Floor != 0))
            throw new InvalidOperationException("The house plan cannot be projected.");

        return plan.Rooms.ToDictionary(room => room.Position, ResolveRoom);
    }

    private void ValidatePlan(PlayerOwnedHousePlan plan, IHouseRoomTopology topology,
        IReadOnlyDictionary<int, MapRegionTemplate> templates, IReadOnlyDictionary<int, IGameObjectDefinition> definitions,
        IReadOnlyDictionary<HouseRoomPosition, RoomProjection> projections)
    {
        if (!topology.IsConnected(plan))
            throw new InvalidOperationException("The house plan cannot be projected.");
        foreach (var room in plan.Rooms)
            ValidateRoomPlacement(room, room.Position == plan.Entrance, projections[room.Position], templates, definitions);
    }

    private void ValidateRoomPlacement(HouseRoomPlacement room, bool isEntrance, RoomProjection projection,
        IReadOnlyDictionary<int, MapRegionTemplate> templates,
        IReadOnlyDictionary<int, IGameObjectDefinition> definitions)
    {
        var source = projection.Definition;
        var regionId = ((source.SourceX >> 3) << 8) | (source.SourceY >> 3);
        var markers = templates[regionId].GetSourceObjects(0, source.SourceX & 7, source.SourceY & 7);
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

            foreach (var id in roomMarkers.Select(marker => recipe.PlacedObjectIdFor(hotspot, marker.Id)).Where(id => id > 0))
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

    private RoomProjection ResolveRoom(HouseRoomPlacement room)
    {
        var definition = catalog.Rooms.SingleOrDefault(recipe => recipe.Key == new ConstructionRoomKey(room.RoomKey));
        if (definition is null)
            throw new InvalidOperationException($"Room '{room.RoomKey}' contains an invalid furniture placement.");

        var hotspots = new List<HotspotProjection>();
        foreach (var hotspot in catalog.Hotspots.Where(candidate => candidate.RoomKey == definition.Key))
        {
            var furnishing = room.Furnishings.SingleOrDefault(placed => placed.HotspotKey == hotspot.Key);
            var recipe = furnishing is null ? null : catalog.Furniture.SingleOrDefault(candidate =>
                candidate.Key == new ConstructionFurnitureKey(furnishing.RecipeKey));
            if (furnishing is not null && (furnishing.Portal is not null || recipe?.HotspotGroup != hotspot.FurnitureGroup))
                throw new InvalidOperationException($"Room '{room.RoomKey}' contains an invalid furniture placement.");
            hotspots.Add(new HotspotProjection(hotspot, recipe));
        }

        if (room.Furnishings.Any(furnishing => hotspots.All(placement => placement.Hotspot.Key != furnishing.HotspotKey)))
            throw new InvalidOperationException($"Room '{room.RoomKey}' contains an invalid furniture placement.");

        return new RoomProjection(definition, hotspots);
    }

    internal sealed record RoomProjection(ConstructionRoomDefinition Definition, IReadOnlyList<HotspotProjection> Hotspots);

    internal sealed record HotspotProjection(ConstructionHotspotDefinition Hotspot, ConstructionFurnitureDefinition? Recipe);
}

internal sealed record HouseSceneAssets(ConstructionHouseContent HouseContent, IReadOnlyDictionary<int, MapRegionTemplate> Templates,
    IReadOnlyDictionary<int, IGameObjectDefinition> Definitions, IHouseRoomTopology Topology);

internal sealed record PreparedHouseScene(HouseSceneAssets Assets, MapRegionPartMapping[] Mappings,
    IReadOnlyDictionary<HouseRoomPosition, HouseScenePreparer.RoomProjection> Projections);

internal sealed record PreparedHouseRoom(MapRegionPartMapping Mapping, HouseScenePreparer.RoomProjection Projection);
