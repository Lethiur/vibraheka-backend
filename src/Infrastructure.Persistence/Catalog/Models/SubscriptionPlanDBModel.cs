using Amazon.DynamoDBv2.DataModel;

namespace Infrastructure.Persistence.Catalog.Models;

[DynamoDBTable("Catalog-SubscriptionPlans")]
public class SubscriptionPlanDBModel : ProductDBModel
{
    [DynamoDBHashKey]
    public string SubscriptionPlanID { get => ID; set => ID = value; }
    
    [DynamoDBProperty]
    public bool IncludesFullCatalog { get; set; }
    
}
