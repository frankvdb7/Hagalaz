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

    internal static void Validate(ConstructionKitchenContent kitchen, IReadOnlyList<ConstructionFurnitureDefinition> furniture)
    {
        if (furniture.FirstOrDefault(HasInvalidBehaviorContent) is { } invalidRecipe)
            throw new InvalidOperationException($"The Construction furniture behavior for '{invalidRecipe.Key}' is incomplete or incompatible.");

        if (furniture.FirstOrDefault(recipe => recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenBarrel &&
                !kitchen.Drinks.Any(drink => drink.ItemId == recipe.Content.BarrelDrinkId)) is { } barrel)
            throw new InvalidOperationException($"The Construction barrel '{barrel.Key}' has no matching drink definition.");
    }

    private static bool HasInvalidBehaviorContent(ConstructionFurnitureDefinition recipe)
    {
        var content = recipe.Content;
        var fireplace = recipe.HotspotGroup == ConstructionFurnitureGroup.Fireplace;
        var barrel = recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenBarrel;
        var rug = recipe.HotspotGroup == ConstructionFurnitureGroup.Rug;
        var stove = recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenStove;
        return fireplace != (content.LitObjectId > 0) || barrel != (content.BarrelDrinkId > 0) ||
            rug != (content.RugCornerObjectId > 0) || content.SupportsKettle && !stove;
    }
}
