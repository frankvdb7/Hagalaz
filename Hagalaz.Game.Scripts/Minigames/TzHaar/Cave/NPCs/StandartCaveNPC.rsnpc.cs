using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Npc;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Scripts.Model.Creatures.Npcs;

namespace Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.NPCs
{
    [NpcScriptMetaData([TzHaarConstants.TzKekSplitId])]
    public class StandardCaveNpc : NpcScriptBase
    {
        protected readonly INpcBuilder NpcBuilder;

        public StandardCaveNpc(INpc owner, INpcBuilder npcBuilder, INpcService npcService, ISimplePathFinder pathFinder, IWidgetScriptActivator widgetScriptActivator)
            : base(owner, npcService, pathFinder, widgetScriptActivator) => NpcBuilder = npcBuilder;

        public override bool CanSetTarget(ICreature target)
        {
            if (target.Combat.IsDead || target.Location.Dimension != Owner.Location.Dimension)
            {
                return false;
            }

            if (!target.Area.Script.CanBeAttacked(target, Owner))
            {
                return false;
            }

            return Owner.Area.Script.CanAttack(Owner, target);
        }

        public override bool CanBeAttackedBy(ICreature attacker) =>
            attacker.Location.Dimension == Owner.Location.Dimension &&
            Owner.Viewport.VisibleCreatures.Contains(attacker) &&
            Owner.Definition.Attackable;

        public override bool IsAggressiveTowards(ICreature creature) => creature is ICharacter;

        public override bool CanAttack(ICreature target) => true;

        public override bool CanRespawn() => false;

        public override void AggressivenessTick()
        {
            if (Owner.Combat.IsInCombat())
            {
                return;
            }

            var character = Owner.Viewport.VisibleRegions
                .SelectMany(r => r.FindAllCharacters())
                .FirstOrDefault(c => !c.Combat.IsDead && c.Location.Dimension == Owner.Location.Dimension);
            if (character != null)
            {
                Owner.Combat.SetTarget(character.Handle);
            }
        }
    }
}
