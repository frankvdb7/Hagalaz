namespace Hagalaz.Data.Entities;

public class CombatRangedCompatibilityProfileException
{
    public int ProfileId { get; set; }
    public ushort AmmoFamily { get; set; }
    public virtual CombatRangedCompatibilityProfile Profile { get; set; } = null!;
}
