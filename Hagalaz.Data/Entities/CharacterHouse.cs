namespace Hagalaz.Data.Entities;

public class CharacterHouse
{
    public virtual uint MasterId { get; set; }
    public virtual byte Layout { get; set; }
    public virtual string? PlotData { get; set; }
}
