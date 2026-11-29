using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Common.Data;

namespace Hagalaz.Services.GameWorld.Data;

public sealed class MagicTeleportDefinitionRepository(HagalazDbContext context)
    : RepositoryBase<SkillsMagicTeleportDefinition>(context), IMagicTeleportDefinitionRepository;
