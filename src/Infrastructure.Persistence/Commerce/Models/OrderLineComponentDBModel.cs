using Amazon.DynamoDBv2.DataModel;
using Infrastructure.Persistence.Converters;
using NMoneys;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Converters;

namespace Infrastructure.Persistence.Commerce.Models;

public class OrderLineComponentDBModel
{
    [DynamoDBProperty]
    public string OrderLineComponentID { get; set; } = string.Empty;
    [DynamoDBProperty]
    public string OrderLineID { get; set; } = string.Empty;
    [DynamoDBProperty]
    public string ReferenceID { get; set; } = string.Empty;
    [DynamoDBProperty]
    public string ProductNameSnapshot { get; set; } = string.Empty;
    [DynamoDBProperty(typeof(EnumStringConverter<ProductType>))]
    public ProductType ProductTypeSnapshot { get; set; }
    [DynamoDBProperty]
    public int Quantity { get; set; }
    [DynamoDBProperty(typeof(MoneyConverter))]
    public Money AllocatedAmount { get; set; }
}
