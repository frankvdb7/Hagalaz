namespace Hagalaz.Game.Scripts.Skills.Prayer;

/// <summary>
///     Contains ash script.
/// </summary>
public class StandardAsh(IPrayerService prayerService)
    : StandardPrayerOfferingItem(prayerService, null, "You scatter the ashes.");
