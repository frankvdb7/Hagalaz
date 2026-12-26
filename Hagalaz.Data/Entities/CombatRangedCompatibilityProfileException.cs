namespace Hagalaz.Data.Entities;

public class CombatRangedCompatibilityProfileException
{
    public int ProfileId { get; set; }
    public string AmmoFamily { get; set; } = null!;
    public virtual CombatRangedCompatibilityProfile Profile { get; set; } = null!;
}
