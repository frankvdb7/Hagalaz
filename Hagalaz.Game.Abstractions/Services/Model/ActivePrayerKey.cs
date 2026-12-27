using System;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;

namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// Value object representing the canonical persisted key of an active standard prayer or Ancient Curse.
/// </summary>
public readonly record struct ActivePrayerKey
{
    private readonly string? _value;

    private ActivePrayerKey(string value) => _value = value;

    /// <summary>
    /// Gets the canonical key text, or an empty string for <see cref="None"/>.
    /// </summary>
    public string Value => _value ?? string.Empty;

    /// <summary>
    /// Gets a value indicating whether this instance represents <see cref="None"/>.
    /// </summary>
    public bool IsNone => string.IsNullOrEmpty(_value);

    /// <summary>
    /// Represents an unset active prayer key.
    /// </summary>
    public static ActivePrayerKey None => default;

    /// <summary>
    /// Creates an <see cref="ActivePrayerKey"/> from a standard prayer.
    /// </summary>
    public static ActivePrayerKey From(NormalPrayer prayer) =>
        prayer.IsNone ? None : new ActivePrayerKey(prayer.Value);

    /// <summary>
    /// Creates an <see cref="ActivePrayerKey"/> from an Ancient Curse.
    /// </summary>
    public static ActivePrayerKey From(AncientCurses curse) =>
        curse.IsNone ? None : new ActivePrayerKey(curse.Value);

    /// <summary>
    /// Attempts to parse a canonical key matching a known standard prayer or Ancient Curse using ordinal comparison.
    /// </summary>
    public static bool TryParse(string? value, out ActivePrayerKey key)
    {
        if (NormalPrayer.TryParse(value, out var standard))
        {
            key = From(standard);
            return true;
        }

        if (AncientCurses.TryParse(value, out var curse))
        {
            key = From(curse);
            return true;
        }

        key = None;
        return false;
    }

    public bool Equals(ActivePrayerKey other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
