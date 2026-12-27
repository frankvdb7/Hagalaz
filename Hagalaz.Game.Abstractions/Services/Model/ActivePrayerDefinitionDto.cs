using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;

namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// Immutable read model for an active standard prayer or Ancient Curse definition.
/// </summary>
public sealed record ActivePrayerDefinitionDto
{
    /// <summary>
    /// Gets the prayer book that owns this definition.
    /// </summary>
    public PrayerBook Book { get; init; }

    /// <summary>
    /// Gets the zero-based slot index within the prayer book.
    /// </summary>
    public int SlotIndex { get; init; }

    /// <summary>
    /// Gets the canonical key for the prayer or curse.
    /// </summary>
    public ActivePrayerKey PrayerKey { get; init; }

    /// <summary>
    /// Gets the standard prayer enum value when <see cref="Book"/> is <see cref="PrayerBook.StandardBook"/>.
    /// </summary>
    public NormalPrayer? StandardPrayer { get; init; }

    /// <summary>
    /// Gets the Ancient Curse enum value when <see cref="Book"/> is <see cref="PrayerBook.CursesBook"/>.
    /// </summary>
    public AncientCurses? AncientCurse { get; init; }

    /// <summary>
    /// Gets the minimum Prayer level required to activate this prayer or curse.
    /// </summary>
    public int RequiredLevel { get; init; }

    /// <summary>
    /// Gets the base drain interval in milliseconds per prayer point before prayer bonus scaling.
    /// </summary>
    public int BaseDrainIntervalMs { get; init; }

    /// <summary>
    /// Gets the client activation bit position used in the prayer activation bitmask configuration.
    /// </summary>
    public int ActivationBit { get; init; }

    /// <summary>
    /// Gets the sorted slot indices within the same prayer book that are deactivated when this prayer or curse activates.
    /// </summary>
    public ImmutableArray<int> DeactivatesSlots { get; init; } = [];
}
