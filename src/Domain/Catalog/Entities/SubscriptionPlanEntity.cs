namespace VibraHeka.Domain.Catalog.Entities;

public class SubscriptionPlanEntity : ProductEntity
{
    public string SubscriptionPlanID { get => ID; set => ID = value; }
    public bool IncludesFullCatalog { get; set; }
}
