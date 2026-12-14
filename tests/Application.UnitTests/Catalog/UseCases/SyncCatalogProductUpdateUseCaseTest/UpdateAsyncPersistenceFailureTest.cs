using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Common.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.UseCases.SyncCatalogProductUpdateUseCaseTest;

[TestFixture]
[Category("Unit")]
public sealed class UpdateAsyncPersistenceFailureTest : GenericSyncCatalogProductUpdateUseCaseTest
{
    [Test]
    [DisplayName("Should compensate the gateway update when the atomic local write fails")]
    public async Task ShouldCompensateGatewayWhenAtomicLocalWriteFails()
    {
        // Given: the external update succeeds but the local atomic write fails.
        TransactionalWriteBatch? committedBatch = null;
        ProductUpdateWritePortMock
            .SetupSequence(port => port.UpdateProductInGatewayAsync(
                "gateway-product-001", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value))
            .ReturnsAsync(Result.Success(Unit.Value));
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => committedBatch = batch)
            .ReturnsAsync(Result.Failure<Unit>(DomainErrors.GenericError));

        // When: the catalog update is coordinated.
        Result<Unit> result = await UseCase.UpdateAsync(Request, CancellationToken.None);

        // Then: the product is restored in the gateway and the domain persistence error is returned.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with value: '{(result.IsSuccess ? result.Value : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo(Request.PersistenceFailureError),
            $"Expected '{Request.PersistenceFailureError}' but got '{result.Error}'");
        Assert.That(committedBatch, Is.Not.Null, "Expected the failed transaction batch");
        Assert.That(committedBatch!.Operations, Has.Count.EqualTo(2),
            $"Expected both local writes in the failed batch but got {committedBatch.Operations.Count}");
        ProductUpdateWritePortMock.Verify(port => port.UpdateProductInGatewayAsync(
            "gateway-product-001", "New name", "New description", CancellationToken.None), Times.Once);
        ProductUpdateWritePortMock.Verify(port => port.UpdateProductInGatewayAsync(
            "gateway-product-001", "Old name", "Old description", CancellationToken.None), Times.Once);
        SellableItemWritePortMock.Verify(port => port.UpdateSellableItem(
            It.Is<VibraHeka.Domain.Catalog.Entities.SellableItemEntity>(item =>
                item.Name == "New name" &&
                item.LastModifiedBy == "admin-user-001")), Times.Once);
        TransactionStoreMock.Verify(store => store.CommitAsync(committedBatch, CancellationToken.None), Times.Once);
        SellableItemPortMock.Verify(port => port.GetSellableItemByProductReferenceAsync(
            Request.ProductReference, CancellationToken.None), Times.Once);
        SellableItemPortMock.VerifyNoOtherCalls();
        SellableItemWritePortMock.VerifyNoOtherCalls();
        ProductUpdateWritePortMock.VerifyNoOtherCalls();
        TransactionStoreMock.VerifyNoOtherCalls();
        ProductWriteOperationMock.VerifyNoOtherCalls();
        SellableWriteOperationMock.VerifyNoOtherCalls();
    }
}
