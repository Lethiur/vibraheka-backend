using CSharpFunctionalExtensions;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Coordinates committing local catalog updates with external payment gateway synchronization.
/// Replaced by an Outbox batch dispatcher once asynchronous DynamoDB Streams sync is introduced.
/// </summary>
public interface ICatalogProductUpdateDispatcher
{
    Task<Result<Unit>> CommitWithExternalSyncAsync(
        TransactionalWriteBatch batch,
        CatalogProductUpdateRequest request,
        SellableItemEntity? sellableItem,
        bool requiresExternalSync,
        CancellationToken cancellationToken);
}
