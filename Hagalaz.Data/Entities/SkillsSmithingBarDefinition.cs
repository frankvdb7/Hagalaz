using System.Collections.Generic;

namespace Hagalaz.Data.Entities;

public class SkillsSmithingBarDefinition
{
    public ushort BarId { get; set; }
    public byte RequiredSmithingLevel { get; set; }
    public decimal SmeltingExperience { get; set; }
    public decimal ForgingExperience { get; set; }
    public ICollection<SkillsSmithingOreRequirement> OreRequirements { get; set; } = new List<SkillsSmithingOreRequirement>();
    public ICollection<SkillsSmithingForgingOption> ForgingOptions { get; set; } = new List<SkillsSmithingForgingOption>();
}
