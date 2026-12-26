using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Configuration;
using Hagalaz.Game.Scripts.Model.Maps;
using Microsoft.Extensions.Options;

namespace Hagalaz.Game.Scripts.Minigames.TzHaar.Cave
{
    [AreaScriptMetaData([18])]
    public class TzHaarFightCaves : AreaScript
    {
        public TzHaarFightCaves(IOptions<WorldOptions> worldOptions) : base(worldOptions) { }

        public override ILocation GetRespawnLocation(ICharacter character) => TzHaarConstants.CaveEntrance;

        public override bool CanDoStandardTeleport(ICharacter character)
        {
            character.SendChatMessage("You cannot teleport out of the Fight Cave.");
            return false;
        }

        public override bool CanDoItemTeleport(ICharacter character, IItem item)
        {
            character.SendChatMessage("You cannot teleport out of the Fight Cave.");
            return false;
        }

        public override void OnCreatureEnterArea(ICreature creature)
        {
            base.OnCreatureEnterArea(creature);
            if (creature is not ICharacter character)
            {
                return;
            }

            if (!character.HasScript<TzHaarCaveScript>())
            {
                character.AddScript<TzHaarCaveScript>();
            }
        }

        public override void OnCreatureExitArea(ICreature creature)
        {
            base.OnCreatureExitArea(creature);
            if (creature is not ICharacter character)
            {
                return;
            }

            if (!Equals(creature.Area.Script))
            {
                character.TryRemoveScript<TzHaarCaveScript>();
            }
        }

        public override void RenderExitArea(ICreature creature)
        {
            base.RenderExitArea(creature);
            if (creature is not ICharacter character)
            {
                return;
            }

            if (!Equals(creature.Area.Script))
            {
                var toClose = character.Widgets.GetOpenWidget(TzHaarConstants.WaveWidgetId);
                if (toClose != null)
                {
                    character.Widgets.CloseWidget(toClose);
                }
            }
        }

        protected override void Initialize()
        {
        }
    }
}
