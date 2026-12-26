using System.Linq;
using Hagalaz.Data.Entities;

namespace Hagalaz.Services.GameWorld.Data;

public interface IRangedEquipmentDefinitionRepository
{
    IQueryable<CombatRangedCompatibilityProfile> FindAllCompatibilityProfiles();
    IQueryable<CombatRangedAmmoDefinition> FindAllAmmoDefinitions();
}
