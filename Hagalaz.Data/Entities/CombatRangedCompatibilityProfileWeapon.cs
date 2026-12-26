namespace Hagalaz.Data.Entities;

public class CombatRangedCompatibilityProfileWeapon
{
    public ushort WeaponItemId { get; set; }
    public int ProfileId { get; set; }
    public virtual CombatRangedCompatibilityProfile Profile { get; set; } = null!;
}
