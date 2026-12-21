namespace Hagalaz.Data.Entities;

public class SkillsConstructionHotspotDefinition
{
    public virtual string RoomKey { get; set; } = null!;
    public virtual string HotspotKey { get; set; } = null!;
    public virtual string FurnitureGroup { get; set; } = null!;
    public virtual int PrimaryMarkerId { get; set; }
    public virtual int? CompanionMarkerId { get; set; }
    public virtual int? CornerMarkerId { get; set; }
    public virtual string? AdditionalMarkerIdsJson { get; set; }
}
