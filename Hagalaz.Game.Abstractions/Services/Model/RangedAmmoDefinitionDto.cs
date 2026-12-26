namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// Immutable definition metadata for a ranged ammunition item.
/// </summary>
public sealed record RangedAmmoDefinitionDto
{
    public required int ItemId { get; init; }
    public required RangedAmmoKind Kind { get; init; }
    public required RangedAmmoFamily Family { get; init; }
    public byte? StandardTier { get; init; }
    public double? ActivationChance { get; init; }
}
