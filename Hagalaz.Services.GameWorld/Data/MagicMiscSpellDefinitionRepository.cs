using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Common.Data;

namespace Hagalaz.Services.GameWorld.Data;

public sealed class MagicMiscSpellDefinitionRepository(HagalazDbContext context)
    : RepositoryBase<SkillsMagicMiscSpellDefinition>(context), IMagicMiscSpellDefinitionRepository;
