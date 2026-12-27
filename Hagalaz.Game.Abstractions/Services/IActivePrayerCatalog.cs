using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

/// <summary>
/// Provides preloaded active standard prayer and Ancient Curse definition metadata.
/// </summary>
public interface IActivePrayerCatalog
{
    /// <summary>
    /// Gets all standard prayer definitions ordered by slot index.
    /// </summary>
    IReadOnlyList<ActivePrayerDefinitionDto> StandardPrayers { get; }

    /// <summary>
    /// Gets all Ancient Curse definitions ordered by slot index.
    /// </summary>
    IReadOnlyList<ActivePrayerDefinitionDto> AncientCurses { get; }

    /// <summary>
    /// Gets the active prayer definition for the specified standard prayer.
    /// </summary>
    /// <param name="prayer">The standard prayer.</param>
    /// <returns>The definition for <paramref name="prayer"/>.</returns>
    ActivePrayerDefinitionDto GetDefinition(NormalPrayer prayer);

    /// <summary>
    /// Gets the active prayer definition for the specified Ancient Curse.
    /// </summary>
    /// <param name="curse">The Ancient Curse.</param>
    /// <returns>The definition for <paramref name="curse"/>.</returns>
    ActivePrayerDefinitionDto GetDefinition(AncientCurses curse);

    /// <summary>
    /// Attempts to resolve the active prayer definition for the specified standard prayer.
    /// </summary>
    /// <param name="prayer">The standard prayer.</param>
    /// <param name="definition">When this method returns <c>true</c>, contains the resolved definition.</param>
    /// <returns><c>true</c> if the definition was found; otherwise, <c>false</c>.</returns>
    bool TryGetDefinition(NormalPrayer prayer, out ActivePrayerDefinitionDto definition);

    /// <summary>
    /// Attempts to resolve the active prayer definition for the specified Ancient Curse.
    /// </summary>
    /// <param name="curse">The Ancient Curse.</param>
    /// <param name="definition">When this method returns <c>true</c>, contains the resolved definition.</param>
    /// <returns><c>true</c> if the definition was found; otherwise, <c>false</c>.</returns>
    bool TryGetDefinition(AncientCurses curse, out ActivePrayerDefinitionDto definition);

    /// <summary>
    /// Attempts to resolve the standard prayer enum value for the specified zero-based slot index.
    /// </summary>
    /// <param name="slotIndex">The zero-based slot index.</param>
    /// <param name="prayer">When this method returns <c>true</c>, contains the resolved standard prayer.</param>
    /// <returns><c>true</c> if a loaded standard prayer exists at <paramref name="slotIndex"/>; otherwise, <c>false</c>.</returns>
    bool TryGetStandardPrayer(int slotIndex, out NormalPrayer prayer);

    /// <summary>
    /// Attempts to resolve the Ancient Curse enum value for the specified zero-based slot index.
    /// </summary>
    /// <param name="slotIndex">The zero-based slot index.</param>
    /// <param name="curse">When this method returns <c>true</c>, contains the resolved Ancient Curse.</param>
    /// <returns><c>true</c> if a loaded Ancient Curse exists at <paramref name="slotIndex"/>; otherwise, <c>false</c>.</returns>
    bool TryGetAncientCurse(int slotIndex, out AncientCurses curse);
}
