namespace Hagalaz.Data.Entities;

public class SkillsSmithingForgingOption
{
    public virtual ushort BarId { get; set; }
    public virtual byte Position { get; set; }
    public virtual ushort? ProductId { get; set; }
    public virtual ushort ProductCount { get; set; }
    public virtual byte RequiredSmithingLevel { get; set; }
    public virtual byte RequiredBarCount { get; set; }
    public virtual SkillsSmithingBarDefinition Bar { get; set; } = null!;
}
