namespace Hagalaz.Data.Entities;

public class CombatRangedAmmoDefinition
{
    public ushort ItemId { get; set; }
    public string AmmoKind { get; set; } = null!;
    public string Family { get; set; } = null!;
    public byte? StandardTier { get; set; }
    public decimal? ActivationChance { get; set; }
}
