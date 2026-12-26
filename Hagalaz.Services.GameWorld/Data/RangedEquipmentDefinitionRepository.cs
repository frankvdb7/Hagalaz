using System.Linq;
using Hagalaz.Data;
using Hagalaz.Data.Entities;

namespace Hagalaz.Services.GameWorld.Data;

public sealed class RangedEquipmentDefinitionRepository : IRangedEquipmentDefinitionRepository
{
    private readonly HagalazDbContext _context;

    public RangedEquipmentDefinitionRepository(HagalazDbContext context) => _context = context;

    public IQueryable<CombatRangedCompatibilityProfile> FindAllCompatibilityProfiles() =>
        _context.CombatRangedCompatibilityProfiles;

    public IQueryable<CombatRangedAmmoDefinition> FindAllAmmoDefinitions() =>
        _context.CombatRangedAmmoDefinitions;
}
