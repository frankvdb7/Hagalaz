namespace Hagalaz.Data.Entities;

public class SkillsThievingPickpocketNpc
{
    public virtual int DefinitionId { get; set; }
    public virtual ushort NpcId { get; set; }
    public virtual SkillsThievingPickpocketDefinition Definition { get; set; } = null!;
}
