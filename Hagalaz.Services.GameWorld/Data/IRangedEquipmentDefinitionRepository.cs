using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;

namespace Hagalaz.Services.GameWorld.Data;

public interface IRangedEquipmentDefinitionRepository
{
    Task<IReadOnlyList<CombatRangedCompatibilityProfile>> FindAllCompatibilityProfilesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CombatRangedAmmoDefinition>> FindAllAmmoDefinitionsAsync(CancellationToken cancellationToken = default);
}
