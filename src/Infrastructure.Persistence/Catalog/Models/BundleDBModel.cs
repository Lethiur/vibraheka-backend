using Amazon.DynamoDBv2.DataModel;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Models;

namespace Infrastructure.Persistence.Catalog.Models;

[DynamoDBTable("Catalog-Bundles")]
public class BundleDBModel : BaseAuditableDBModel
{
    [DynamoDBHashKey]
    public string BundleID { get; set; } = string.Empty;
    [DynamoDBProperty]
    public string Name { get; set; } = string.Empty;
    [DynamoDBProperty]
    public string Description { get; set; } = string.Empty;
    [DynamoDBProperty]
    public bool IsActive { get; set; }
    [DynamoDBProperty]
    public List<BundleItemDBModel> Items { get; set; } = [];
}
