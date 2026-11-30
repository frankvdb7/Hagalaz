using System.Collections.Generic;

namespace Hagalaz.Data.Entities;

public class SkillsThievingPickpocketDefinition
{
    public virtual int DefinitionId { get; set; }
    public virtual byte RequiredLevel { get; set; }
    public virtual decimal Experience { get; set; }
    public virtual byte FailureDamage { get; set; }
    public virtual byte ExtraLootThievingLevel { get; set; }
    public virtual byte ExtraLootAgilityLevel { get; set; }
    public virtual ICollection<SkillsThievingPickpocketNpc> Npcs { get; set; } = new List<SkillsThievingPickpocketNpc>();
}
