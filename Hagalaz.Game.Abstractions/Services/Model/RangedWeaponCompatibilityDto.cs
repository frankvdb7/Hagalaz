using System.Collections.Frozen;
using System.Collections.Generic;

namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// Immutable ranged weapon compatibility profile backed by a <see cref="FrozenSet{T}"/> for zero-allocation hot-path checks.
/// </summary>
public sealed class RangedWeaponCompatibilityDto
{
    private readonly FrozenSet<RangedAmmoFamily> _allowedExceptionFamilies;

    public RangedWeaponCompatibilityDto(
        int profileId,
        string profileName,
        RangedWeaponKind weaponKind,
        byte? maxStandardTier,
        RangedAmmoFamily? selfAmmoFamily,
        FrozenSet<RangedAmmoFamily> allowedExceptionFamilies)
    {
        ProfileId = profileId;
        ProfileName = profileName;
        WeaponKind = weaponKind;
        MaxStandardTier = maxStandardTier;
        SelfAmmoFamily = selfAmmoFamily;
        _allowedExceptionFamilies = allowedExceptionFamilies;
    }

    public int ProfileId { get; }
    public string ProfileName { get; }
    public RangedWeaponKind WeaponKind { get; }
    public byte? MaxStandardTier { get; }
    public RangedAmmoFamily? SelfAmmoFamily { get; }
    public IReadOnlySet<RangedAmmoFamily> AllowedExceptionFamilies => _allowedExceptionFamilies;
    public bool UsesSelfAmmunition => SelfAmmoFamily.HasValue;

    /// <summary>
    /// Determines whether the specified quiver ammunition definition is compatible with this weapon profile.
    /// Self-ammunition weapons do not consume quiver ammunition and always return <c>false</c>.
    /// </summary>
    public bool IsCompatibleWith(RangedAmmoDefinitionDto ammo)
    {
        if (UsesSelfAmmunition)
        {
            return false;
        }

        var expectedKind = WeaponKind == RangedWeaponKind.Bow ? RangedAmmoKind.Arrow : RangedAmmoKind.Bolt;
        if (ammo.Kind != expectedKind)
        {
            return false;
        }

        if (MaxStandardTier.HasValue && ammo.StandardTier.HasValue && ammo.StandardTier.Value <= MaxStandardTier.Value)
        {
            return true;
        }

        return _allowedExceptionFamilies.Contains(ammo.Family);
    }
}
