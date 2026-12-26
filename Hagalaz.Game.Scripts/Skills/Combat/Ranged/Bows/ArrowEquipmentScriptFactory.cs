using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Combat.Ranged.Bows
{
    public class ArrowEquipmentScriptFactory : IEquipmentScriptFactory
    {
        private readonly IRangedEquipmentCatalog _rangedEquipmentCatalog;

        public ArrowEquipmentScriptFactory(IRangedEquipmentCatalog rangedEquipmentCatalog) =>
            _rangedEquipmentCatalog = rangedEquipmentCatalog;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            var arrowsType = typeof(Arrows);

            foreach (var ammo in _rangedEquipmentCatalog.FindAmmoByKind(RangedAmmoKind.Arrow))
            {
                yield return (ammo.ItemId, arrowsType);
            }
        }
    }
}
