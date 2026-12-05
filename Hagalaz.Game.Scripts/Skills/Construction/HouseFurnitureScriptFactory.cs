using System;
using System.Linq;
using System.Threading.Tasks;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseFurnitureScriptFactory(IConstructionCatalog catalog) : IGameObjectScriptFactory
{
    public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts()
    {
        await Task.CompletedTask;
        var markerIds = catalog.Hotspots.SelectMany(hotspot => hotspot.MarkerIds());
        var furnitureIds = catalog.Furniture.SelectMany(recipe => recipe.PlacedObjectIds());
        foreach (var id in markerIds.Concat(furnitureIds).Distinct())
            yield return (id, typeof(HouseObject));
    }
}
