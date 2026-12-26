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
        kind = value switch
        {
            "Arrow" => Arrow,
            "Bolt" => Bolt,
            _ => default
        };
        return !string.IsNullOrEmpty(kind._value);
    }

    public bool Equals(RangedAmmoKind other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
