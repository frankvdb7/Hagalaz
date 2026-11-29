using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;

namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// A persisted ordinary spellbook teleport definition exposed to gameplay code.
/// </summary>
public sealed record TeleportSpellDto
{
    public int ButtonId { get; init; }

    public MagicBook SpellBook { get; init; }

    public int CoordX { get; init; }

    public int CoordY { get; init; }

    public int CoordZ { get; init; }

    public int Distance { get; init; }

    public int RequiredLevel { get; init; }

    public double Experience { get; init; }

    public ImmutableArray<RuneType> RequiredRunes { get; init; }

    public ImmutableArray<int> RequiredRuneCounts { get; init; }
}
