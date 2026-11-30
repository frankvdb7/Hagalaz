namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>A pickpocket definition exposed to game scripts.</summary>
public sealed record ThievingPickpocketDefinitionDto
{
    public required int DefinitionId { get; init; }
    public required int NpcId { get; init; }
    public required int RequiredLevel { get; init; }
    public required double Experience { get; init; }
    public required int FailureDamage { get; init; }
    public required int ExtraLootThievingLevel { get; init; }
    public required int ExtraLootAgilityLevel { get; init; }
}

/// <summary>A stall or chest definition exposed to game scripts.</summary>
public sealed record ThievingStallDefinitionDto
{
    public required int DefinitionId { get; init; }
    public required int GameObjectId { get; init; }
    public required int RequiredLevel { get; init; }
    public required double Experience { get; init; }
    public required int RespawnTicks { get; init; }
    public required int NpcOwnerId { get; init; }
    public required int EmptyGameObjectId { get; init; }
}
