namespace VibraHeka.Domain.Catalog.Entities;

public class BundleEntity : BaseAuditableEntity
{
    public string BundleID { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public List<BundleItemEntity> Items { get; set; } = [];
}
