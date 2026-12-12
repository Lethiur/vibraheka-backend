using CSharpFunctionalExtensions;
using MediatR;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Models;

namespace VibraHeka.Domain.Catalog.Ports.Out;

public interface ISellableItemPort
{
    public Task<Result<SellableItemEntity>> GetSellableItemByIdAsync(string sellableItemId, CancellationToken cancellationToken);

    public Task<Result<SellableItemEntity>> GetSellableItemByReferenceAsync(string referenceID, CancellationToken cancellationToken);

    /// <summary>
    /// Loads sellables and their prices for a set of references in bulk.
    /// </summary>
    public Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetSellableItemsByReferencesAsync(
        IReadOnlyCollection<string> referenceIDs, CancellationToken cancellationToken);

    public Task<Result<SellableItemEntity>> GetSellableItemByProductReferenceAsync(
        ProductReference productReference, CancellationToken cancellationToken);

    public Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetSellableItemsByProductReferencesAsync(
        IReadOnlyCollection<ProductReference> productReferences, CancellationToken cancellationToken);

    public Task<Result<Unit>> DeactivateSellableItemAsync(string referenceID, CancellationToken cancellationToken);

    public Task<Result<Unit>> ActivateSellableItemAsync(string referenceID, CancellationToken cancellationToken);

    public Task<Result<Unit>> DeleteSellableItemAsync(string referenceID, CancellationToken cancellationToken);

    public Task<Result<Unit>> UpdateNameAsync(string sellableItemId, string name, string modifiedBy,
        CancellationToken cancellationToken);
}
