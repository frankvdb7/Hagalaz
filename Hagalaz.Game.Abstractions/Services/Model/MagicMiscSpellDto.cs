using Hagalaz.Game.Abstractions.Model.Creatures.Characters;

namespace Hagalaz.Game.Abstractions.Services.Model;

public sealed record MagicMiscSpellDto
{
    public MagicMiscSpellId Id { get; init; }
    public int RequiredLevel { get; init; }
    public double BaseExperience { get; init; }
    public RuneType[] RequiredRunes { get; init; } = [];
    public int[] RequiredRuneCounts { get; init; } = [];
}

public enum MagicMiscSpellId
{
    BonesToBananas,
    BonesToPeaches,
    LowLevelAlchemy,
    HighLevelAlchemy
}
