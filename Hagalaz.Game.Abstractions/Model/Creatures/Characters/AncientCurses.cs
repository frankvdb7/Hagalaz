using System;
using System.Collections.Immutable;

namespace Hagalaz.Game.Abstractions.Model.Creatures.Characters;

/// <summary>
/// Value object identifying a curse in the Ancient Curses prayer book.
/// </summary>
public readonly record struct AncientCurses
{
    private readonly string? _value;
    private readonly int _slotIndexPlusOne;

    private AncientCurses(string value, int slotIndex)
    {
        _value = value;
        _slotIndexPlusOne = slotIndex + 1;
    }

    /// <summary>
    /// Gets the canonical key for this Ancient Curse, or an empty string for <see cref="None"/>.
    /// </summary>
    public string Value => _value ?? string.Empty;

    /// <summary>
    /// Gets a value indicating whether this instance represents <see cref="None"/>.
    /// </summary>
    public bool IsNone => string.IsNullOrEmpty(_value);

    /// <summary>
    /// Gets the zero-based slot index within the Ancient Curses book, or <c>-1</c> for <see cref="None"/>.
    /// </summary>
    public int SlotIndex => _slotIndexPlusOne - 1;

    /// <summary>
    /// Gets the owning prayer book.
    /// </summary>
    public PrayerBook Book => PrayerBook.CursesBook;

    /// <summary>
    /// Represents no Ancient Curse.
    /// </summary>
    public static AncientCurses None => default;

    /// <summary>Protects one additional item upon death.</summary>
    public static AncientCurses ProtectItem { get; } = new(nameof(ProtectItem), 0);
    /// <summary>Saps opponent's Attack, Strength, and Defence.</summary>
    public static AncientCurses SapWarrior { get; } = new(nameof(SapWarrior), 1);
    /// <summary>Saps opponent's Ranged and Defence.</summary>
    public static AncientCurses SapRanger { get; } = new(nameof(SapRanger), 2);
    /// <summary>Saps opponent's Magic and Defence.</summary>
    public static AncientCurses SapMage { get; } = new(nameof(SapMage), 3);
    /// <summary>Saps opponent's special attack energy.</summary>
    public static AncientCurses SapSpirit { get; } = new(nameof(SapSpirit), 4);
    /// <summary>Increases Strength and Defence, but lowers Attack.</summary>
    public static AncientCurses Berserker { get; } = new(nameof(Berserker), 5);
    /// <summary>Deflects a portion of incoming Summoning damage back to the attacker.</summary>
    public static AncientCurses DeflectSummoning { get; } = new(nameof(DeflectSummoning), 6);
    /// <summary>Deflects a portion of incoming Magic damage back to the attacker.</summary>
    public static AncientCurses DeflectMagic { get; } = new(nameof(DeflectMagic), 7);
    /// <summary>Deflects a portion of incoming Ranged damage back to the attacker.</summary>
    public static AncientCurses DeflectMissiles { get; } = new(nameof(DeflectMissiles), 8);
    /// <summary>Deflects a portion of incoming Melee damage back to the attacker.</summary>
    public static AncientCurses DeflectMelee { get; } = new(nameof(DeflectMelee), 9);
    /// <summary>Heals the user by a fraction of the melee damage dealt while draining the opponent's Attack.</summary>
    public static AncientCurses LeechAttack { get; } = new(nameof(LeechAttack), 10);
    /// <summary>Heals the user by a fraction of the ranged damage dealt while draining the opponent's Ranged.</summary>
    public static AncientCurses LeechRanged { get; } = new(nameof(LeechRanged), 11);
    /// <summary>Heals the user by a fraction of the magic damage dealt while draining the opponent's Magic.</summary>
    public static AncientCurses LeechMagic { get; } = new(nameof(LeechMagic), 12);
    /// <summary>Drains the opponent's Defence.</summary>
    public static AncientCurses LeechDefence { get; } = new(nameof(LeechDefence), 13);
    /// <summary>Heals the user by a fraction of the melee damage dealt while draining the opponent's Strength.</summary>
    public static AncientCurses LeechStrength { get; } = new(nameof(LeechStrength), 14);
    /// <summary>Restores run energy while active.</summary>
    public static AncientCurses LeechEnergy { get; } = new(nameof(LeechEnergy), 15);
    /// <summary>Restores special attack energy.</summary>
    public static AncientCurses LeechSpecialAttack { get; } = new(nameof(LeechSpecialAttack), 16);
    /// <summary>Deals damage to nearby enemies upon the user's death.</summary>
    public static AncientCurses Wrath { get; } = new(nameof(Wrath), 17);
    /// <summary>Heals the user for a portion of the damage they deal, while also damaging their prayer points.</summary>
    public static AncientCurses SoulSplit { get; } = new(nameof(SoulSplit), 18);
    /// <summary>Greatly increases Attack, Strength, and Defence while draining the opponent's corresponding stats.</summary>
    public static AncientCurses Turmoil { get; } = new(nameof(Turmoil), 19);

    private static readonly PrayerValueObjectRegistry<AncientCurses> _registry = new(
    [
        ProtectItem, SapWarrior, SapRanger, SapMage, SapSpirit,
        Berserker, DeflectSummoning, DeflectMagic, DeflectMissiles, DeflectMelee,
        LeechAttack, LeechRanged, LeechMagic, LeechDefence, LeechStrength,
        LeechEnergy, LeechSpecialAttack, Wrath, SoulSplit, Turmoil
    ], static curse => curse.Value);

    /// <summary>
    /// Gets all Ancient Curses ordered by slot index.
    /// </summary>
    public static ImmutableArray<AncientCurses> All => _registry.All;

    /// <summary>
    /// Attempts to parse a canonical Ancient Curse key using ordinal comparison.
    /// </summary>
    public static bool TryParse(string? value, out AncientCurses curse) => _registry.TryParse(value, out curse);

    /// <summary>
    /// Attempts to resolve an Ancient Curse by its zero-based slot index.
    /// </summary>
    public static bool TryFromSlot(int slotIndex, out AncientCurses curse) => _registry.TryFromSlot(slotIndex, out curse);

    public bool Equals(AncientCurses other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
