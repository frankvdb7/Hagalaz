using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Scripts.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Areas.Edgeville.GameObjects;

[GameObjectScriptMetaData([26945])]
public sealed class EdgevilleWell(WaterContainerFiller water) : GameObjectScript
{
    public override bool UseItemOnGameObject(IItem used, ICharacter character) =>
        used.Id == 229 && water.TryFill(used, character, "the well");
}
