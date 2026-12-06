using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Skills.Cooking;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseKitchenObject(HouseConstructionInteraction construction, WaterContainerFiller water,
    KitchenSupplies kitchen, HouseTea tea) : GameObjectScript
{
    protected override void Initialize() { }

    public override void OnCharacterClickPerform(ICharacter clicker, GameObjectClickType clickType)
    {
        if (construction.TryHandleClick(clicker, Owner, clickType))
            return;

        if (clickType == GameObjectClickType.Option1Click && construction.FindInstalledKitchenFurniture(clicker, Owner) is { } furnishing &&
            kitchen.GetItems(furnishing).Count > 0)
        {
            construction.OfferSupplies(clicker, Owner, furnishing);
            return;
        }

        base.OnCharacterClickPerform(clicker, clickType);
    }

    public override bool UseItemOnGameObject(IItem used, ICharacter character)
    {
        var installed = construction.FindInstalledKitchenFurniture(character, Owner);
        if (installed is null)
            return construction.TryInstallFlatpack(used, character, Owner) || base.UseItemOnGameObject(used, character);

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

        return construction.TryInstallFlatpack(used, character, Owner) || base.UseItemOnGameObject(used, character);
    }
}
