namespace Hagalaz.Data.Entities;

public class SkillsConstructionRoomDefinition
{
    public virtual string RoomKey { get; set; } = null!;
    public virtual byte RequiredLevel { get; set; }
    public virtual int CoinCost { get; set; }
}
