using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseFurnitureScriptFactory(IConstructionCatalog catalog) : IGameObjectScriptFactory
{
    public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts()
    {
        await Task.CompletedTask;
        var scripts = new Dictionary<int, Type>();
        foreach (var id in catalog.Hotspots.SelectMany(hotspot => hotspot.MarkerIds()).Distinct())
            scripts.TryAdd(id, typeof(HouseObject));

        foreach (var recipe in catalog.Furniture)
        {
            var script = recipe.HotspotGroup switch
            {
                var group when group == ConstructionFurnitureGroup.Fireplace => typeof(HouseFireplaceObject),
                var group when group == ConstructionFurnitureGroup.DiningBench => typeof(HouseDiningBenchObject),
                var group when group == ConstructionFurnitureGroup.KitchenBarrel || group == ConstructionFurnitureGroup.KitchenSink ||
                    group == ConstructionFurnitureGroup.KitchenStove => typeof(HouseKitchenObject),
                _ when recipe.Content?.SupplyItemIds.Length > 0 => typeof(HouseKitchenObject),
                _ => typeof(HouseObject)
            };
            foreach (var id in recipe.PlacedObjectIds())
                scripts[id] = script;
            if (recipe.Content is { LitObjectId: > 0 } content)
                scripts[content.LitObjectId] = typeof(HouseFireplaceObject);
        }

        scripts[catalog.HouseContent.EntranceObjectId] = typeof(HouseObject);
        scripts[catalog.HouseContent.ExitPortalObjectId] = typeof(HouseObject);
        foreach (var doorwayId in catalog.HouseContent.DoorwayObjectIds)
            scripts[doorwayId] = typeof(HouseObject);

        foreach (var (id, script) in scripts)
            yield return (id, script);
    }
}
