using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Domain.Catalog.Entities;

public class BundleItemEntity : BaseAuditableEntity
{
    public string BundleItemID { get; set; } = string.Empty;
    public string BundleID { get; set; } = string.Empty;
    /// <summary>
    /// Identifies the catalog entry included in the bundle. The type disambiguates
    /// recordings, events, plans and other product kinds that share the catalog.
    /// </summary>
    public string ReferenceID { get; set; } = string.Empty;
    public ProductType ProductType { get; set; }
    public int Quantity { get; set; }
}
