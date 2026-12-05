namespace Hagalaz.Data.Entities;

public class CharacterHouse
{
    public virtual uint MasterId { get; set; }
    public virtual string PlotData { get; set; } = null!;
}
