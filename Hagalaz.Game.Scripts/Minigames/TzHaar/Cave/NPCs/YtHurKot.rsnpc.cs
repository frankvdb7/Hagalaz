using System.Linq;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Common;
using Hagalaz.Game.Scripts.Model.Creatures.Npcs;

namespace Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.NPCs
{
    [NpcScriptMetaData([TzHaarConstants.YtHurKotId])]
    public class YtHurKot : NpcScriptBase
    {
        private INpc? _jad;
        private int _healTick;
        private bool _despawning;

        private readonly INpcService _npcRegistration;
        private readonly IMapRegionService _regionManager;

        public YtHurKot(INpc owner, INpcService npcService, IMapRegionService regionManager,
            ISimplePathFinder pathFinder, IWidgetScriptActivator widgetScriptActivator)
            : base(owner, npcService, pathFinder, widgetScriptActivator)
        {
            _npcRegistration = npcService;
            _regionManager = regionManager;
            FindJad();
        }

        public void BindToJad(INpc jad) => _jad = jad;

        public override bool CanRespawn() => false;

        public override bool CanBeAttackedBy(ICreature attacker) =>
            attacker.Location.Dimension == Owner.Location.Dimension &&
            Owner.Viewport.VisibleCreatures.Contains(attacker) &&
            Owner.Definition.Attackable;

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

        public override void Tick()
        {
            if (_jad == null)
            {
                FindJad();
            }

            if (_jad == null || _jad.Combat.IsDead || _jad.Location.Dimension != Owner.Location.Dimension)
            {
                if (!_despawning)
                {
                    _despawning = true;
                    Owner.QueueTask(_ => _npcRegistration.UnregisterAsync(Owner));
                }

                return;
            }

            if (Owner.Combat.IsDead)
            {
                return;
            }

            if (!Owner.Combat.IsInCombat())
            {
                if (Owner.WithinRange(_jad, 1))
                {
                    HealJad();
                }
                else
                {
                    var path = Owner.PathFinder.Find(Owner, _jad, true);
                    if (path.Successful || path.MovedNear)
                    {
                        Owner.Movement.AddToQueue(path);
                    }
                }
            }

            _healTick++;
        }

        public override void OnInterrupt(object source) => _healTick = 0;

        private void FindJad()
        {
            var active = _regionManager.FindRegionsByDimension(Owner.Location.Dimension);
            foreach (var region in active)
            {
                foreach (var npc in region.FindAllNpcs())
                {
                    if (npc.Appearance.CompositeID == TzHaarConstants.TzTokJadId)
                    {
                        _jad = npc;
                        return;
                    }
                }
            }
        }

        private void HealJad()
        {
            if (_jad == null || _healTick < 5 || _jad.Statistics.LifePoints >= _jad.Definition.MaxLifePoints)
            {
                return;
            }

            Owner.FaceCreature(_jad);
            Owner.QueueGraphic(Graphic.Create(444));
            _jad.Statistics.HealLifePoints(RandomStatic.Generator.Next(0, 100));
            _healTick = 0;
        }
    }
}
