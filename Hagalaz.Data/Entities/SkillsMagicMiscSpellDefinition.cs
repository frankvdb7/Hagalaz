namespace Hagalaz.Data.Entities;

public class SkillsMagicMiscSpellDefinition
{
    public string SpellId { get; set; } = null!;
    public byte RequiredLevel { get; set; }
    public decimal BaseExperience { get; set; }
    public string RequiredRunes { get; set; } = null!;
    public string RequiredRuneCounts { get; set; } = null!;
}
