using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Model.GameObjects;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseDiningBenchObject(HouseConstructionInteraction construction) : GameObjectScript
{
    protected override void Initialize() { }

    public override void OnCharacterClickPerform(ICharacter clicker, GameObjectClickType clickType)
    {
        if (construction.TryHandleClick(clicker, Owner, clickType))
            return;

        if (clickType == GameObjectClickType.Option1Click && construction.FindInstalledFurniture(clicker, Owner) is
            { HotspotGroup: var group } && group == ConstructionFurnitureGroup.DiningBench)
        {
            new DiningBenchSeat(Owner).Sit(clicker);
            return;
        }

        base.OnCharacterClickPerform(clicker, clickType);
    }

    public override bool UseItemOnGameObject(IItem used, ICharacter character) =>
        construction.TryInstallFlatpack(used, character, Owner) || base.UseItemOnGameObject(used, character);
}
