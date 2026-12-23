namespace Hagalaz.Data.Entities;

public class SkillsConstructionProgressionDefinition
{
    public virtual byte Id { get; set; }
    public virtual int HousePrice { get; set; }
    public virtual byte InitialPlotWidth { get; set; }
    public virtual byte InitialRoomLimit { get; set; }
    public virtual string PlotWidthsJson { get; set; } = null!;
    public virtual string RoomLimitsJson { get; set; } = null!;
    public virtual string HouseContentJson { get; set; } = null!;
}
