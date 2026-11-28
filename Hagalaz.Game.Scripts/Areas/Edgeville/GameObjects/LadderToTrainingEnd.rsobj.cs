using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Scripts.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Areas.Edgeville.GameObjects
{
    /// <summary>
    ///     Contains ladder script.
    /// </summary>
    [GameObjectScriptMetaData([12389])]
    public class LadderToTrainingEnd : GameObjectScript
    {
        /// <summary>
        ///     Initializes this script.
        /// </summary>
        protected override void Initialize()
        {
        }

        /// <summary>
        ///     Happens on character click.
        /// </summary>
        public override void OnCharacterClickPerform(ICharacter clicker, GameObjectClickType clickType)
        {
            if (clickType == GameObjectClickType.Option1Click)
            {
                ClimbTo(clicker, Location.Create(2842, 9823, 0, 0), 827);
                return;
            }

            base.OnCharacterClickPerform(clicker, clickType);
        }
    }
}