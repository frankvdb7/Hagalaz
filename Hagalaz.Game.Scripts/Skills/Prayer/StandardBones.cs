namespace Hagalaz.Game.Scripts.Skills.Prayer;

/// <summary>
///     Contains bones script.
/// </summary>
public class StandardBones(IPrayerService prayerService)
    : StandardPrayerOfferingItem(prayerService, "You dig a hole in the ground.", "You bury the bones.");
