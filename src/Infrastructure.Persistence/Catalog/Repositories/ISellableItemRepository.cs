using CSharpFunctionalExtensions;
using MediatR;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Models;

namespace Infrastructure.Persistence.Catalog.Repositories;

public interface ISellableItemRepository
{
    Task<Result<SellableItemEntity>> GetByReferenceIdAsync(string referenceId, CancellationToken ct);

    Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetByReferenceIdsAsync(
        IReadOnlyCollection<string> referenceIds, CancellationToken ct);

    Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetByProductReferencesAsync(
        IReadOnlyCollection<ProductReference> productReferences, CancellationToken ct);

    Task<Result<SellableItemEntity>> FindByIDAsync(string sellableItemId, CancellationToken cancellationToken);

    Task<Result<Unit>> UpdateNameAsync(string sellableItemId, string name, string modifiedBy,
        CancellationToken cancellationToken);
}

