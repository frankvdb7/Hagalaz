using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Data;

public sealed class ActivePrayerDefinitionRepository(HagalazDbContext context) : IActivePrayerDefinitionRepository
{
    public async Task<IReadOnlyList<SkillsActivePrayerDefinition>> FindAllAsync(CancellationToken cancellationToken = default) =>
        await context.SkillsActivePrayerDefinitions
            .Include(definition => definition.Deactivations)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
}
