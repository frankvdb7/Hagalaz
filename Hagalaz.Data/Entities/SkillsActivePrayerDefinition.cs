using System.Collections.Generic;

namespace Hagalaz.Data.Entities;

public class SkillsActivePrayerDefinition
{
    public string PrayerBook { get; set; } = null!;
    public byte SlotIndex { get; set; }
    public string PrayerKey { get; set; } = null!;
    public byte RequiredLevel { get; set; }
    public int BaseDrainIntervalMs { get; set; }
    public byte ActivationBit { get; set; }
    public virtual ICollection<SkillsActivePrayerDeactivation> Deactivations { get; set; } = new List<SkillsActivePrayerDeactivation>();
}
