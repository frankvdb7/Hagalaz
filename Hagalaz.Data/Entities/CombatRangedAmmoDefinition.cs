namespace Hagalaz.Data.Entities;

public class CombatRangedAmmoDefinition
{
    public ushort ItemId { get; set; }
    public byte AmmoKind { get; set; }
    public ushort Family { get; set; }
    public byte? StandardTier { get; set; }
    public decimal? ActivationChance { get; set; }
}
