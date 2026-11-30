using System.Linq;
using Hagalaz.Data;
using Hagalaz.Data.Entities;

namespace Hagalaz.Services.GameWorld.Data;

public sealed class ThievingDefinitionRepository : IThievingDefinitionRepository
{
    private readonly HagalazDbContext _context;

    public ThievingDefinitionRepository(HagalazDbContext context) => _context = context;

    public IQueryable<SkillsThievingPickpocketDefinition> FindAllPickpocketDefinitions() => _context.SkillsThievingPickpocketDefinitions;

    public IQueryable<SkillsThievingStallDefinition> FindAllStallDefinitions() => _context.SkillsThievingStallDefinitions;
}
