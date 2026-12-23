using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Logic.Characters.Model;

namespace Hagalaz.Services.GameWorld.Logic.Characters.Messages
{
    public record CharacterHydrated
    {
        public required uint MasterId { get; init; }
        public required Guid CorrelationId { get; init; }
        public required HydratedAppearanceDto Appearance { get; init; }
        public required HydratedDetailsDto Details { get; init; }
        public required HydratedStatisticsDto Statistics { get; init; }
        public required HydratedItemCollectionDto ItemCollection { get; init; }
        public required HydratedFamiliarDto Familiar { get; init; }
        public required HydratedMusicDto Music { get; init; }
        public required HydratedFarmingDto Farming { get; init; }
        public required HydratedSlayerDto Slayer { get; init; }
        public required HydratedNotesDto Notes { get; init; }
        public required HydratedProfileDto Profile { get; init; }
        public required HydratedItemAppearanceCollectionDto ItemAppearanceCollection { get; init; }
        public required HydratedStateDto State { get; init; }
        public long SnapshotRevision { get; init; }
        public PlayerOwnedHousePlan? HousePlan { get; init; }
    }
}
