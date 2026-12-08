using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Services;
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
        }

        scripts[catalog.HouseContent.EntranceObjectId] = typeof(HouseObject);
        scripts[catalog.HouseContent.ExitPortalObjectId] = typeof(HouseObject);
        foreach (var doorwayId in catalog.HouseContent.DoorwayObjectIds)
            scripts[doorwayId] = typeof(HouseObject);

        foreach (var (id, script) in scripts)
            yield return (id, script);
    }

    internal static void Validate(ConstructionKitchenContent kitchen, IReadOnlyList<ConstructionHotspotDefinition> hotspots,
        IReadOnlyList<ConstructionFurnitureDefinition> furniture)
    {
        foreach (var recipe in furniture)
        {
            var content = recipe.Content;
            var fireplace = recipe.HotspotGroup == ConstructionFurnitureGroup.Fireplace;
            var barrel = recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenBarrel;
            var rug = recipe.HotspotGroup == ConstructionFurnitureGroup.Rug;
            var stove = recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenStove;
            if (fireplace != (content.LitObjectId > 0) || barrel != (content.BarrelDrinkId > 0) ||
                rug != (content.RugCornerObjectId > 0) || content.SupportsKettle && !stove)
                throw new InvalidOperationException($"The Construction furniture behavior for '{recipe.Key}' is incomplete or incompatible.");

            if (fireplace && (content.LitObjectId == recipe.ObjectId || content.LitObjectId == recipe.CompanionObjectId ||
                content.LitObjectId == content.RugCornerObjectId))
                throw new InvalidOperationException($"The Construction fireplace '{recipe.Key}' has a conflicting lit object ID.");

            if (barrel && !kitchen.Drinks.Any(drink => drink.ItemId == content.BarrelDrinkId))
                throw new InvalidOperationException($"The Construction barrel '{recipe.Key}' has no matching drink definition.");
        }

        var groups = furniture.Select(recipe => recipe.HotspotGroup).ToHashSet();
        if (hotspots.Any(hotspot => !groups.Contains(hotspot.FurnitureGroup)))
            throw new InvalidOperationException("The Construction hotspot catalog references an unsupported furniture behavior.");
    }
}
