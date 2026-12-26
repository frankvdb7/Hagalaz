using Hagalaz.Game.Abstractions.Builders.Npc;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;

namespace Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.NPCs
{
    [NpcScriptMetaData([TzHaarConstants.TzKekId, TzHaarConstants.TzKekVariantId])]
    public class TzKek : StandardCaveNpc
    {
        public TzKek(INpc owner, INpcBuilder npcBuilder, INpcService npcService, ISimplePathFinder pathFinder, IWidgetScriptActivator widgetScriptActivator)
            : base(owner, npcBuilder, npcService, pathFinder, widgetScriptActivator) { }

        public override int OnAttack(ICreature attacker, DamageType damageType, int damage)
        {
            if (!Owner.Combat.IsDead && damageType is DamageType.StandardMelee or DamageType.FullMelee)
            {
                Owner.Combat.PerformAttack(new AttackParams
                {
                    Damage = 10,
                    DamageType = DamageType.Reflected,
                    Target = attacker.Handle
                });
            }

            return base.OnAttack(attacker, damageType, damage);
        }
    }
}
