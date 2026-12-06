using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Skills.Cooking;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseKitchenObject(HouseConstructionInteraction construction, WaterContainerFiller water,
    KitchenSupplies kitchen, HouseTea tea) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType == GameObjectClickType.Option1Click && Construction.FindInstalledKitchenFurniture(clicker, Owner) is { } furnishing &&
            kitchen.GetItems(furnishing).Count > 0)
        {
            Construction.OfferSupplies(clicker, Owner, furnishing);
            return true;
        }

        return false;
    }

    public override bool UseItemOnGameObject(IItem used, ICharacter character)
    {
        var installed = Construction.FindInstalledKitchenFurniture(character, Owner);
        if (installed is null)
            return base.UseItemOnGameObject(used, character);

        switch (installed.HotspotGroup)
        {
            case var group when group == ConstructionFurnitureGroup.KitchenBarrel && used.Id == kitchen.BeerGlassItemId:
                return kitchen.TryFillGlass(character, installed, used);
            case var group when group == ConstructionFurnitureGroup.KitchenStove && used.Id == tea.FullKettleItemId:
                return tea.TryBoil(character, Owner, used, installed);
            case var group when group == ConstructionFurnitureGroup.KitchenStove && used.ItemScript is RawFood food:
                return food.TryCookFood(character, Owner, used);
            case var group when group == ConstructionFurnitureGroup.KitchenSink &&
                                water.TryFill(used, character, "the sink", tea.KettleItemId, tea.FullKettleItemId):
                return true;
        }

        return base.UseItemOnGameObject(used, character);
    }
}
