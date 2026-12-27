namespace Hagalaz.Data.Entities;

public class SkillsActivePrayerDeactivation
{
    public string PrayerBook { get; set; } = null!;
    public byte SlotIndex { get; set; }
    public byte DeactivatesSlotIndex { get; set; }
}
