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

        internal static bool CanTargetInCave(INpc owner, ICreature target) =>
            !target.Combat.IsDead &&
            target.Location.Dimension == owner.Location.Dimension &&
            target.Area.Script.CanBeAttacked(target, owner) &&
            owner.Area.Script.CanAttack(owner, target);

        internal static bool CanBeAttackedInCave(INpc owner, ICreature attacker) =>
            attacker.Location.Dimension == owner.Location.Dimension &&
            owner.Viewport.VisibleCreatures.Contains(attacker) &&
            owner.Definition.Attackable;

        public override bool CanSetTarget(ICreature target) => CanTargetInCave(Owner, target);

        public override bool CanBeAttackedBy(ICreature attacker) => CanBeAttackedInCave(Owner, attacker);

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
