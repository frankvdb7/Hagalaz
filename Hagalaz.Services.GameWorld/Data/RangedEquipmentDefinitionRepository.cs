using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Data;

public sealed class RangedEquipmentDefinitionRepository : IRangedEquipmentDefinitionRepository
{
    private readonly HagalazDbContext _context;

    public RangedEquipmentDefinitionRepository(HagalazDbContext context) => _context = context;

    public async Task<IReadOnlyList<CombatRangedCompatibilityProfile>> FindAllCompatibilityProfilesAsync(CancellationToken cancellationToken = default) =>
        await _context.CombatRangedCompatibilityProfiles
            .Include(profile => profile.Weapons)
            .Include(profile => profile.Exceptions)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CombatRangedAmmoDefinition>> FindAllAmmoDefinitionsAsync(CancellationToken cancellationToken = default) =>
        await _context.CombatRangedAmmoDefinitions
            .AsNoTracking()
            .ToListAsync(cancellationToken);
}
