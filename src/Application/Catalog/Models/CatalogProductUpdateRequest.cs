using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Models;

namespace VibraHeka.Application.Catalog.Models;

/// <summary>
/// Describes a product update and all local writes that must commit with its sellable catalog record.
/// </summary>
public sealed record CatalogProductUpdateRequest
{
    public required ProductReference ProductReference { get; init; }
    public required ProductEntity CurrentProduct { get; init; }
    public required ProductEntity UpdatedProduct { get; init; }
    public required ITransactionalWriteOperation ProductWriteOperation { get; init; }
    public required string PersistenceFailureError { get; init; }
}
