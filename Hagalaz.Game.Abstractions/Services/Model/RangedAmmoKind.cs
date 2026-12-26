using System;

namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// Value object identifying the ranged ammunition class for compatibility matching.
/// </summary>
public readonly record struct RangedAmmoKind
{
    private readonly string? _value;

    private RangedAmmoKind(string value) => _value = value;

    public string Value => _value ?? string.Empty;

    public static RangedAmmoKind Arrow { get; } = new("Arrow");
    public static RangedAmmoKind Bolt { get; } = new("Bolt");

    public static bool TryParse(string? value, out RangedAmmoKind kind)
    {
        if (string.Equals(value, Arrow.Value, StringComparison.Ordinal))
        {
            kind = Arrow;
            return true;
        }

        if (string.Equals(value, Bolt.Value, StringComparison.Ordinal))
        {
            kind = Bolt;
            return true;
        }

        kind = default;
        return false;
    }

    public bool Equals(RangedAmmoKind other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
