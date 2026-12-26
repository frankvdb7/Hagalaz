using System;

namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// Value object identifying the ranged weapon class for ammunition compatibility matching.
/// </summary>
public readonly record struct RangedWeaponKind
{
    private readonly string? _value;

    private RangedWeaponKind(string value) => _value = value;

    public string Value => _value ?? string.Empty;

    public static RangedWeaponKind Bow { get; } = new("Bow");
    public static RangedWeaponKind Crossbow { get; } = new("Crossbow");

    public RangedAmmoKind CompatibleAmmoKind =>
        this == Bow ? RangedAmmoKind.Arrow :
        this == Crossbow ? RangedAmmoKind.Bolt :
        throw new InvalidOperationException($"Unsupported ranged weapon kind '{Value}'.");

    public static bool TryParse(string? value, out RangedWeaponKind kind)
    {
        if (string.Equals(value, Bow.Value, StringComparison.Ordinal))
        {
            kind = Bow;
            return true;
        }

        if (string.Equals(value, Crossbow.Value, StringComparison.Ordinal))
        {
            kind = Crossbow;
            return true;
        }

        kind = default;
        return false;
    }

    public bool Equals(RangedWeaponKind other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
