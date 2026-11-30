namespace Hagalaz.Data.Entities;

public class SkillsThievingStallGameObject
{
    public virtual int DefinitionId { get; set; }
    public virtual int GameObjectId { get; set; }
    public virtual SkillsThievingStallDefinition Definition { get; set; } = null!;
}
