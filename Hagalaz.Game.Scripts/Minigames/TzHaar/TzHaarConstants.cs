using Hagalaz.Game.Abstractions.Model;

namespace Hagalaz.Game.Scripts.Minigames.TzHaar
{
    public static class TzHaarConstants
    {
        public const string ProfileMinigamesTzhaarCaves = "minigames.tzhaar_caves";

        public const int FireCapeItemId = 6570;
        public const int TokkulItemId = 6529;
        public const int WaveWidgetId = 316;
        public const int WaveConfigId = 639;

        public const int TzKekId = 2736;
        public const int TzKekVariantId = 2737;
        public const int TzKekSplitId = 2738;
        public const int TzTokJadId = 2745;
        public const int YtHurKotId = 2746;

        public const int CaveMinX = 4416;
        public const int CaveMaxX = 4479;
        public const int CaveMinY = 5120;
        public const int CaveMaxY = 5183;

        /// <summary>
        ///     The tzhaar mej jal npc id.
        /// </summary>
        public static readonly int TzhaarMejJal = 2617;

        /// <summary>
        ///     The cave entrance.
        /// </summary>
        public static readonly ILocation CaveEntrance = Location.Create(4608, 5129, 0, 0);

        /// <summary>
        ///     The cave center.
        /// </summary>
        public static readonly ILocation CaveCenter = Location.Create(4446, 5152, 0, 0);

        public static ILocation[] CreateSpawnLocations(int dimensionId) =>
        [
            Location.Create(4467, 5147, 0, dimensionId),
            Location.Create(4453, 5163, 0, dimensionId),
            Location.Create(4462, 5175, 0, dimensionId),
            Location.Create(4455, 5134, 0, dimensionId),
            Location.Create(4427, 5132, 0, dimensionId),
            Location.Create(4427, 5140, 0, dimensionId),
            Location.Create(4438, 5162, 0, dimensionId),
            Location.Create(4430, 5170, 0, dimensionId)
        ];

        public static int CalculateTokkulReward(int waveId) => waveId <= 1 ? 0 : (int)(waveId * 6d * (waveId * 0.34));
    }
}
