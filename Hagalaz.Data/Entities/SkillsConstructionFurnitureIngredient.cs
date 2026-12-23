namespace Hagalaz.Data.Entities;

public class SkillsConstructionFurnitureIngredient
{
    public virtual string FurnitureKey { get; set; } = null!;
    public virtual byte Order { get; set; }
    public virtual ushort ItemId { get; set; }
    public virtual byte Count { get; set; }
}
