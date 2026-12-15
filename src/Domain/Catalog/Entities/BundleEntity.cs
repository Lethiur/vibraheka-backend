namespace VibraHeka.Domain.Catalog.Entities;

public class BundleEntity : ProductEntity
{
    public string BundleID
    {
        get => ID;
        set => ID = value;
    }

    public List<BundleItemEntity> Items { get; set; } = [];
}
