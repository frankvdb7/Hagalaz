namespace Hagalaz.Data.Entities;

public class SkillsSmithingForgingOption
{
    public ushort BarId { get; set; }
    public byte Position { get; set; }
    public ushort? ProductId { get; set; }
    public ushort ProductCount { get; set; }
    public byte RequiredSmithingLevel { get; set; }
    public byte RequiredBarCount { get; set; }
    public SkillsSmithingBarDefinition Bar { get; set; } = null!;
}
