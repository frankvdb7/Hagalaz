using System.Collections.Generic;

namespace Hagalaz.Data.Entities;

public class SkillsThievingStallDefinition
{
    public virtual int DefinitionId { get; set; }
    public virtual byte RequiredLevel { get; set; }
    public virtual decimal Experience { get; set; }
    public virtual int RespawnTicks { get; set; }
    public virtual short NpcOwnerId { get; set; }
    public virtual int EmptyGameObjectId { get; set; }
    public virtual ICollection<SkillsThievingStallGameObject> GameObjects { get; set; } = new List<SkillsThievingStallGameObject>();
}
