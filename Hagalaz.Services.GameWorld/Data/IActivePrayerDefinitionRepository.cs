using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;

namespace Hagalaz.Services.GameWorld.Data;

public interface IActivePrayerDefinitionRepository
{
    Task<IReadOnlyList<SkillsActivePrayerDefinition>> FindAllAsync(CancellationToken cancellationToken = default);
}
