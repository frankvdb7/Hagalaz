namespace Hagalaz.Data.Entities;

public class SkillsSmithingOreRequirement
{
    public virtual ushort BarId { get; set; }
    public virtual byte Position { get; set; }
    public virtual ushort OreId { get; set; }
    public virtual ushort OreCount { get; set; }
    public virtual SkillsSmithingBarDefinition Bar { get; set; } = null!;
}
