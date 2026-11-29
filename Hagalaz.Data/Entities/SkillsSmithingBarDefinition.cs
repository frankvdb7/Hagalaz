using System.Collections.Generic;

namespace Hagalaz.Data.Entities;

public class SkillsSmithingBarDefinition
{
    public virtual ushort BarId { get; set; }
    public virtual byte DisplayOrder { get; set; }
    public virtual byte RequiredSmithingLevel { get; set; }
    public virtual decimal SmeltingExperience { get; set; }
    public virtual decimal ForgingExperience { get; set; }
    public virtual ICollection<SkillsSmithingOreRequirement> OreRequirements { get; set; } = new List<SkillsSmithingOreRequirement>();
    public virtual ICollection<SkillsSmithingForgingOption> ForgingOptions { get; set; } = new List<SkillsSmithingForgingOption>();
}
