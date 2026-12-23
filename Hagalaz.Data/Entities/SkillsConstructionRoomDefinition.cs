namespace Hagalaz.Data.Entities;

public class SkillsConstructionRoomDefinition
{
    public virtual string RoomKey { get; set; } = null!;
    public virtual string? DisplayName { get; set; }
    public virtual int? TemplateSourceX { get; set; }
    public virtual int? TemplateSourceY { get; set; }
    public virtual byte RequiredLevel { get; set; }
    public virtual int CoinCost { get; set; }
}
