using System.Collections.Generic;

namespace Hagalaz.Data.Entities;

public class SkillsConstructionFurnitureDefinition
{
    public virtual string FurnitureKey { get; set; } = null!;
    public virtual int PlacedObjectId { get; set; }
    public virtual ushort PreviewItemId { get; set; }
    public virtual byte RequiredLevel { get; set; }
    public virtual string NailItemIds { get; set; } = null!;
    public virtual byte NailCount { get; set; }
    public virtual ushort HammerItemId { get; set; }
    public virtual ushort SawItemId { get; set; }
    public virtual string HotspotGroup { get; set; } = "Chair";
    public virtual string? PredecessorKey { get; set; }
    public virtual ushort FlatpackItemId { get; set; }
    public virtual byte FlatpackLevelLimit { get; set; }
    public virtual byte RequiredCookingLevel { get; set; }
    public virtual int CompanionObjectId { get; set; }
    public virtual decimal Experience { get; set; }
    public virtual string ContentJson { get; set; } = "{}";
    public virtual ICollection<SkillsConstructionFurnitureIngredient> Ingredients { get; set; } = [];
}
