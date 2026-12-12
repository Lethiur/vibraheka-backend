using NMoneys;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Application.Catalog.Models;

/// <summary>
/// Encapsulates the data required to register a sellable item in the payment gateway and catalog.
/// </summary>
public sealed record SellableItemRegistrationRequest
{
    public required ProductEntity GatewayProduct { get; init; }
    public required string ReferenceId { get; init; }
    public required string Name { get; init; }
    public required SellableItemType Type { get; init; }
    public required ProductType ProductType { get; init; }
    public required Money Price { get; init; }
    public required PriceKind Kind { get; init; }
    public BillingInterval? Interval { get; init; }
    public IReadOnlyCollection<ITransactionalWriteOperation>? AdditionalWriteOperations { get; init; }
}
