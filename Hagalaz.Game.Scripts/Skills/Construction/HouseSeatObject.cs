using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;
namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseSeatObject(HouseConstructionInteraction construction) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType == GameObjectClickType.Option1Click && Construction.FindInstalledFurniture(clicker, Owner) is
            { HotspotGroup: var group } &&
            (group == ConstructionFurnitureGroup.DiningBench || group == ConstructionFurnitureGroup.Throne))
        {
            new HouseSeat(Owner).Sit(clicker);
            return true;
        }

        return false;
    }
}
