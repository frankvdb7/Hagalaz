using System.Linq;
using Hagalaz.Data.Entities;

namespace Hagalaz.Services.GameWorld.Data;

public interface IThievingDefinitionRepository
{
    IQueryable<SkillsThievingPickpocketDefinition> FindAllPickpocketDefinitions();

    IQueryable<SkillsThievingStallDefinition> FindAllStallDefinitions();
}
