using System.Collections.Generic;

namespace Hagalaz.Data.Entities;

public class CombatRangedCompatibilityProfile
{
    public int ProfileId { get; set; }
    public string Name { get; set; } = null!;
    public string WeaponKind { get; set; } = null!;
    public byte? MaxStandardTier { get; set; }
    public string? SelfAmmoFamily { get; set; }
    public virtual ICollection<CombatRangedCompatibilityProfileWeapon> Weapons { get; set; } = new List<CombatRangedCompatibilityProfileWeapon>();
    public virtual ICollection<CombatRangedCompatibilityProfileException> Exceptions { get; set; } = new List<CombatRangedCompatibilityProfileException>();
}
