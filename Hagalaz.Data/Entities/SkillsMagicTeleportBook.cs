namespace Hagalaz.Data.Entities;

/// <summary>
/// Spellbook values stored by the legacy MySQL enum column for teleport definitions.
/// Numeric values match <c>MagicBook</c> so the loaded entity can be projected directly.
/// </summary>
public enum SkillsMagicTeleportBook
{
    StandartBook = 192,
    AncientBook = 193,
    LunarBook = 430,
    DungeoneeringBook = 950
}
