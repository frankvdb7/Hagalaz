using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Scripts.Model.GameObjects;

namespace Hagalaz.Game.Scripts.GameObjects.Ladders
{
    /// <summary>
    /// </summary>
    [GameObjectScriptMetaData([28714])]
    public class LadderFromSummoningObelisk : GameObjectScript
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
                ClimbTo(clicker, Location.Create(3078, 3493, 0, 0), 828);
                return;
            }

            base.OnCharacterClickPerform(clicker, clickType);
        }
    }
}