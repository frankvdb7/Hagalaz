using System;
using System.Collections.Immutable;

namespace Hagalaz.Game.Abstractions.Model.Creatures.Characters;

/// <summary>
/// Value object identifying a prayer in the standard prayer book.
/// </summary>
public readonly record struct NormalPrayer
{
    private readonly string? _value;
    private readonly int _slotIndexPlusOne;

    private NormalPrayer(string value, int slotIndex)
    {
        _value = value;
        _slotIndexPlusOne = slotIndex + 1;
    }

    /// <summary>
    /// Gets the canonical key for this standard prayer, or an empty string for <see cref="None"/>.
    /// </summary>
    public string Value => _value ?? string.Empty;

    /// <summary>
    /// Gets a value indicating whether this instance represents <see cref="None"/>.
    /// </summary>
    public bool IsNone => string.IsNullOrEmpty(_value);

    /// <summary>
    /// Gets the zero-based slot index within the standard prayer book, or <c>-1</c> for <see cref="None"/>.
    /// </summary>
    public int SlotIndex => _slotIndexPlusOne - 1;

    /// <summary>
    /// Gets the owning prayer book.
    /// </summary>
    public PrayerBook Book => PrayerBook.StandardBook;

    /// <summary>
    /// Represents no standard prayer.
    /// </summary>
    public static NormalPrayer None => default;

    /// <summary>Increases Defence by 5%.</summary>
    public static NormalPrayer ThickSkin { get; } = new(nameof(ThickSkin), 0);
    /// <summary>Increases Strength by 5%.</summary>
    public static NormalPrayer BurstOfStrength { get; } = new(nameof(BurstOfStrength), 1);
    /// <summary>Increases Attack by 5%.</summary>
    public static NormalPrayer ClarityOfThought { get; } = new(nameof(ClarityOfThought), 2);
    /// <summary>Increases Ranged by 5%.</summary>
    public static NormalPrayer SharpEye { get; } = new(nameof(SharpEye), 3);
    /// <summary>Increases Magic by 5%.</summary>
    public static NormalPrayer MysticWill { get; } = new(nameof(MysticWill), 4);
    /// <summary>Increases Defence by 10%.</summary>
    public static NormalPrayer RockSkin { get; } = new(nameof(RockSkin), 5);
    /// <summary>Increases Strength by 10%.</summary>
    public static NormalPrayer SuperhumanStrength { get; } = new(nameof(SuperhumanStrength), 6);
    /// <summary>Increases Attack by 10%.</summary>
    public static NormalPrayer ImprovedReflexes { get; } = new(nameof(ImprovedReflexes), 7);
    /// <summary>Restores stats twice as fast.</summary>
    public static NormalPrayer RapidRestore { get; } = new(nameof(RapidRestore), 8);
    /// <summary>Restores life points over time.</summary>
    public static NormalPrayer RapidHeal { get; } = new(nameof(RapidHeal), 9);
    /// <summary>Protects one additional item upon death.</summary>
    public static NormalPrayer ProtectItem { get; } = new(nameof(ProtectItem), 10);
    /// <summary>Increases Ranged by 10%.</summary>
    public static NormalPrayer HawkEye { get; } = new(nameof(HawkEye), 11);
    /// <summary>Increases Magic by 10%.</summary>
    public static NormalPrayer MysticLore { get; } = new(nameof(MysticLore), 12);
    /// <summary>Increases Defence by 15%.</summary>
    public static NormalPrayer SteelSkin { get; } = new(nameof(SteelSkin), 13);
    /// <summary>Increases Strength by 15%.</summary>
    public static NormalPrayer UltimateStrength { get; } = new(nameof(UltimateStrength), 14);
    /// <summary>Increases Attack by 15%.</summary>
    public static NormalPrayer IncredibleReflexes { get; } = new(nameof(IncredibleReflexes), 15);
    /// <summary>Provides 40% protection against Summoning attacks.</summary>
    public static NormalPrayer ProtectFromSummoning { get; } = new(nameof(ProtectFromSummoning), 16);
    /// <summary>Provides 40% protection against Magic attacks.</summary>
    public static NormalPrayer ProtectFromMagic { get; } = new(nameof(ProtectFromMagic), 17);
    /// <summary>Provides 40% protection against Ranged attacks.</summary>
    public static NormalPrayer ProtectFromRanged { get; } = new(nameof(ProtectFromRanged), 18);
    /// <summary>Provides 40% protection against Melee attacks.</summary>
    public static NormalPrayer ProtectFromMelee { get; } = new(nameof(ProtectFromMelee), 19);
    /// <summary>Increases Ranged by 15%.</summary>
    public static NormalPrayer EagleEye { get; } = new(nameof(EagleEye), 20);
    /// <summary>Increases Magic by 15%.</summary>
    public static NormalPrayer MysticMight { get; } = new(nameof(MysticMight), 21);
    /// <summary>Deals damage to nearby enemies upon death.</summary>
    public static NormalPrayer Retribution { get; } = new(nameof(Retribution), 22);
    /// <summary>Heals the player when their health drops below 10%.</summary>
    public static NormalPrayer Redemption { get; } = new(nameof(Redemption), 23);
    /// <summary>Drains an opponent's prayer points by 1/4 of the damage dealt.</summary>
    public static NormalPrayer Smite { get; } = new(nameof(Smite), 24);
    /// <summary>Increases Attack by 15%, Strength by 18%, and Defence by 20%.</summary>
    public static NormalPrayer Chivalry { get; } = new(nameof(Chivalry), 25);
    /// <summary>Greatly increases life point regeneration.</summary>
    public static NormalPrayer RapidRenewal { get; } = new(nameof(RapidRenewal), 26);
    /// <summary>Increases Attack by 20%, Strength by 23%, and Defence by 25%.</summary>
    public static NormalPrayer Piety { get; } = new(nameof(Piety), 27);
    /// <summary>Increases Ranged by 20% and Defence by 25%.</summary>
    public static NormalPrayer Rigour { get; } = new(nameof(Rigour), 28);
    /// <summary>Increases Magic by 20% and Defence by 25%.</summary>
    public static NormalPrayer Augury { get; } = new(nameof(Augury), 29);

    private static readonly PrayerValueObjectRegistry<NormalPrayer> _registry = new(
    [
        ThickSkin, BurstOfStrength, ClarityOfThought, SharpEye, MysticWill,
        RockSkin, SuperhumanStrength, ImprovedReflexes, RapidRestore, RapidHeal,
        ProtectItem, HawkEye, MysticLore, SteelSkin, UltimateStrength,
        IncredibleReflexes, ProtectFromSummoning, ProtectFromMagic, ProtectFromRanged, ProtectFromMelee,
        EagleEye, MysticMight, Retribution, Redemption, Smite,
        Chivalry, RapidRenewal, Piety, Rigour, Augury
    ], static prayer => prayer.Value);

    /// <summary>
    /// Gets all standard prayers ordered by slot index.
    /// </summary>
    public static ImmutableArray<NormalPrayer> All => _registry.All;

    /// <summary>
    /// Attempts to parse a canonical standard prayer key using ordinal comparison.
    /// </summary>
    public static bool TryParse(string? value, out NormalPrayer prayer) => _registry.TryParse(value, out prayer);

    /// <summary>
    /// Attempts to resolve a standard prayer by its zero-based slot index.
    /// </summary>
    public static bool TryFromSlot(int slotIndex, out NormalPrayer prayer) => _registry.TryFromSlot(slotIndex, out prayer);

    public bool Equals(NormalPrayer other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
