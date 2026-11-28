namespace Hagalaz.Data.Entities;

public class SkillsSmithingOreRequirement
{
    public ushort BarId { get; set; }
    public byte Position { get; set; }
    public ushort OreId { get; set; }
    public ushort OreCount { get; set; }
    public SkillsSmithingBarDefinition Bar { get; set; } = null!;
}
