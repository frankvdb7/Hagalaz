using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Common.Data;

namespace Hagalaz.Services.GameWorld.Data;

public sealed class SmithingDefinitionRepository : RepositoryBase<SkillsSmithingBarDefinition>, ISmithingDefinitionRepository
{
    public SmithingDefinitionRepository(HagalazDbContext context) : base(context)
    {
    }
}
