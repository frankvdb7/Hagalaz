using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

/// <summary>
/// Serves the persisted ordinary spellbook teleport definitions from memory.
/// </summary>
public interface ITeleportSpellCatalog
{
    IReadOnlyList<TeleportSpellDto> Teleports { get; }
}
