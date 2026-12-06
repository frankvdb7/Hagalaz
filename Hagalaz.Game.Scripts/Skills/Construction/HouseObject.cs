using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Scripts.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseObject(HouseConstructionInteraction construction) : GameObjectScript
{
    protected override void Initialize() { }

    public override void OnCharacterClickPerform(ICharacter clicker, GameObjectClickType clickType)
    {
        if (!construction.TryHandleClick(clicker, Owner, clickType))
            base.OnCharacterClickPerform(clicker, clickType);
    }

    public override bool UseItemOnGameObject(IItem used, ICharacter character) =>
        construction.TryInstallFlatpack(used, character, Owner) || base.UseItemOnGameObject(used, character);
}
