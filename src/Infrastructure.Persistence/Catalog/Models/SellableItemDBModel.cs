using Amazon.DynamoDBv2.DataModel;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Converters;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Models;
using VibraHeka.Domain.Catalog.Enums;
using SellableItemType = VibraHeka.Domain.Catalog.Enums.SellableItemType;
namespace Infrastructure.Persistence.Catalog.Models;

[DynamoDBTable("Catalog-SellableItems")]
public class SellableItemDBModel : BaseAuditableDBModel
{
    [DynamoDBHashKey]
    public string SellableItemID { get; set; } = string.Empty;
    [DynamoDBProperty(typeof(EnumStringConverter<SellableItemType>))]
    public SellableItemType Type { get; set; }
    [DynamoDBProperty(typeof(EnumStringConverter<ProductType>))]
    public ProductType? ProductType { get; set; }

    [DynamoDBGlobalSecondaryIndexHashKey("ReferenceID-Index")]
    [DynamoDBProperty]
    public string ReferenceID { get; set; } = string.Empty;

    [DynamoDBProperty]
    public string ExternalProductID { get; set; } = string.Empty;

    [DynamoDBProperty]
    public string Name { get; set; } = string.Empty;
    [DynamoDBProperty]
    public bool IsActive { get; set; }
}
