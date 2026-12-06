using Amazon.DynamoDBv2.DataModel;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Converters;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Models;

namespace Infrastructure.Persistence.Catalog.Models;

public class BundleItemDBModel : BaseAuditableDBModel
{
    [DynamoDBProperty]
    public string BundleItemID { get; set; } = string.Empty;
    [DynamoDBProperty]
    public string BundleID { get; set; } = string.Empty;
    [DynamoDBProperty]
    public string ReferenceID { get; set; } = string.Empty;
    [DynamoDBProperty(typeof(EnumStringConverter<ProductType>))]
    public ProductType ProductType { get; set; }
    [DynamoDBProperty]
    public int Quantity { get; set; }
}
