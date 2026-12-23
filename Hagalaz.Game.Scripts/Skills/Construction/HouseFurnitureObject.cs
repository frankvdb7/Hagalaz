using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public abstract class HouseFurnitureObject(HouseConstructionInteraction construction) : GameObjectScript
{
    protected HouseConstructionInteraction Construction { get; } = construction;

    protected override void Initialize() { }

    public override void OnCharacterClickPerform(ICharacter clicker, GameObjectClickType clickType)
    {
        if (Construction.TryHandleClick(clicker, Owner, clickType) || TryHandleFurnitureClick(clicker, clickType))
            return;

        base.OnCharacterClickPerform(clicker, clickType);
    }

    public override bool UseItemOnGameObject(IItem used, ICharacter character) =>
        Construction.TryInstallFlatpack(used, character, Owner) || base.UseItemOnGameObject(used, character);

    protected virtual bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType) => false;
}
