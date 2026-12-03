using System.Collections.Immutable;

namespace Hagalaz.Game.Abstractions.Services.Model;

public sealed record ConstructionRoomDefinition(string Key, string Name, int RequiredLevel, int CoinCost, int SourceX, int SourceY);

public sealed record ConstructionChairDefinition(string Key, int ObjectId, int PreviewItemId, int RequiredLevel, int PlankItemId, int PlankCount,
    ImmutableArray<int> NailItemIds, int NailCount, int HammerItemId, int SawItemId, double BaseExperience);
