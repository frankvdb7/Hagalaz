namespace Hagalaz.Data.Entities;

public class SkillsConstructionFurnitureDefinition
{
    public virtual string FurnitureKey { get; set; } = null!;
    public virtual int PlacedObjectId { get; set; }
    public virtual ushort PreviewItemId { get; set; }
    public virtual byte RequiredLevel { get; set; }
    public virtual ushort PlankItemId { get; set; }
    public virtual byte PlankCount { get; set; }
    public virtual string NailItemIds { get; set; } = null!;
    public virtual byte NailCount { get; set; }
    public virtual ushort HammerItemId { get; set; }
    public virtual ushort SawItemId { get; set; }
    public virtual decimal Experience { get; set; }
}
