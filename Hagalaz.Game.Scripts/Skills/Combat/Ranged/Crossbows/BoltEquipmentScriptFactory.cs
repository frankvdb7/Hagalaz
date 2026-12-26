using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Combat.Ranged.Crossbows
{
    public class BoltEquipmentScriptFactory : IEquipmentScriptFactory
    {
        private readonly IRangedEquipmentCatalog _rangedEquipmentCatalog;

        public BoltEquipmentScriptFactory(IRangedEquipmentCatalog rangedEquipmentCatalog) =>
            _rangedEquipmentCatalog = rangedEquipmentCatalog;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            var boltsType = typeof(Bolts);

            foreach (var ammo in _rangedEquipmentCatalog.FindAmmoByKind(RangedAmmoKind.Bolt))
            {
                // Mithril grapple (9419) has its own dedicated MithGrapple equipment script.
                if (ammo.Family == RangedAmmoFamily.MithrilGrapple)
                {
                    continue;
                }

                yield return (ammo.ItemId, boltsType);
            }
        }
    }
}
