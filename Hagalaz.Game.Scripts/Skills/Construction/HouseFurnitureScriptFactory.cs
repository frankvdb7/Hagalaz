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
        foreach (var hotspot in catalog.Hotspots)
        {
            foreach (var id in hotspot.MarkerIds())
                scripts.TryAdd(id, typeof(HouseObject));
            if (hotspot.FurnitureGroup.Value == "ChapelWindow")
                scripts.TryAdd(hotspot.PrimaryMarkerId - 2, typeof(HouseObject));
        }

        foreach (var recipe in catalog.Furniture)
        {
            var script = ScriptFor(recipe);
            foreach (var id in recipe.PlacedObjectIds(catalog.HouseContent?.Features?.PortalDestinations))
                scripts[id] = script;
        }

        scripts.TryAdd(HouseChapelAltarObject.GildedAltarId, typeof(HouseChapelAltarObject));
        scripts[catalog.HouseContent.EntranceObjectId] = typeof(HouseObject);
        scripts[catalog.HouseContent.ExitPortalObjectId] = typeof(HouseObject);
        foreach (var doorwayId in catalog.HouseContent.DoorwayObjectIds)
            scripts[doorwayId] = typeof(HouseObject);

        foreach (var (id, script) in scripts)
            yield return (id, script);
    }

    internal static Type ScriptFor(ConstructionFurnitureDefinition recipe) => recipe.HotspotGroup switch
    {
        _ when !recipe.Content.ToolStorePieces.IsDefaultOrEmpty => typeof(HouseToolStoreObject),
        _ when recipe.HotspotGroup.Value is "MenageriePetHouse" or "MenageriePetFeeder" => typeof(HouseMenageriePetObject),
        _ when recipe.Content.StorageCapacity > 0 => typeof(HouseCostumeStorageObject),
        _ when !recipe.Content.TeleportDestinations.IsDefaultOrEmpty => typeof(HouseMountedGloryObject),
        _ when recipe.HotspotGroup.Value == "MenagerieObelisk" => typeof(HouseMenagerieObeliskObject),
        _ when recipe.HotspotGroup.Value == "ChapelMusical" => typeof(HouseChapelMusicalObject),
        _ when recipe.HotspotGroup.Value == "ThroneLever" => typeof(HouseThroneLeverObject),
        _ when recipe.HotspotGroup.Value is "GamesRanging" or "GamesAttackStone" or "GamesElementalBalance" or "GamesRoomGame" or "GamesPrizeChest" => typeof(HouseGamesRoomObject),
        _ when recipe.HotspotGroup.Value is "DungeonDoor" or "OubliettePrison" => typeof(HouseDungeonDoorObject),
        var group when group == ConstructionFurnitureGroup.Bookcase => typeof(HouseBookcaseObject),
        var group when group == ConstructionFurnitureGroup.Fireplace => typeof(HouseFireplaceObject),
        var group when group == ConstructionFurnitureGroup.ChapelLamp => typeof(HouseChapelLampObject),
        var group when group == ConstructionFurnitureGroup.ChapelAltar => typeof(HouseChapelAltarObject),
        var group when group == ConstructionFurnitureGroup.DiningBench || group == ConstructionFurnitureGroup.Throne => typeof(HouseSeatObject),
        var group when group == ConstructionFurnitureGroup.Clock => typeof(HouseClockObject),
        var group when group == ConstructionFurnitureGroup.Wardrobe || group == ConstructionFurnitureGroup.Dresser => typeof(HouseBedroomAppearanceObject),
        var group when group == ConstructionFurnitureGroup.ClockmakingBench => typeof(HouseClockmakingBenchObject),
        var group when group == ConstructionFurnitureGroup.WorkshopRepair => typeof(HouseWorkshopRepairObject),
        var group when group == ConstructionFurnitureGroup.StudyCrystal => typeof(HouseStudyCrystalObject),
        var group when group == ConstructionFurnitureGroup.StudyLectern => typeof(HouseStudyLecternObject),
        var group when group == ConstructionFurnitureGroup.StudyChart => typeof(HouseStudyChartObject),
        var group when group == ConstructionFurnitureGroup.StudyTelescope => typeof(HouseStudyTelescopeObject),
        var group when group == ConstructionFurnitureGroup.PortalFrame || group == ConstructionFurnitureGroup.PortalFocus => typeof(HousePortalChamberObject),
        var group when group == ConstructionFurnitureGroup.KitchenBarrel || group == ConstructionFurnitureGroup.KitchenSink ||
            group == ConstructionFurnitureGroup.KitchenStove => typeof(HouseKitchenObject),
        _ when recipe.Content?.SupplyItemIds.Length > 0 => typeof(HouseKitchenObject),
        _ => typeof(HouseObject)
    };
}
