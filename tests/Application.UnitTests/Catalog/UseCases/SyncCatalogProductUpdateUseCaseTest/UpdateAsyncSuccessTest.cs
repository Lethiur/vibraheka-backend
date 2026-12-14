using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Catalog.Entities;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.UseCases.SyncCatalogProductUpdateUseCaseTest;

[TestFixture]
[Category("Unit")]
public sealed class UpdateAsyncSuccessTest : GenericSyncCatalogProductUpdateUseCaseTest
{
    [Test]
    [DisplayName("Should atomically persist product and sellable name after gateway update")]
    public async Task ShouldAtomicallyPersistProductAndSellableNameAfterGatewayUpdate()
    {
        // Given: gateway and transactional persistence dependencies are successful.
        TransactionalWriteBatch? committedBatch = null;
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => committedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));

        // When: the product update is coordinated.
        Result<Unit> result = await UseCase.UpdateAsync(Request, CancellationToken.None);

        // Then: both local writes are committed together after the exact gateway change.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(committedBatch, Is.Not.Null, "Expected an atomic write batch");
        Assert.That(committedBatch!.Operations, Has.Count.EqualTo(2),
            $"Expected two local operations but got {committedBatch.Operations.Count}");
        Assert.That(committedBatch.Operations, Does.Contain(ProductWriteOperationMock.Object),
            "Expected the domain product write in the batch");
        Assert.That(committedBatch.Operations, Does.Contain(SellableWriteOperationMock.Object),
            "Expected the sellable item write in the batch");
        Assert.That(SellableItem.Name, Is.EqualTo("New name"),
            $"Expected sellable name to update but got '{SellableItem.Name}'");
        Assert.That(SellableItem.LastModifiedBy, Is.EqualTo("admin-user-001"),
            $"Expected audit user but got '{SellableItem.LastModifiedBy}'");
        ProductUpdateWritePortMock.Verify(port => port.UpdateProductInGatewayAsync(
            "gateway-product-001", "New name", "New description", CancellationToken.None), Times.Once);
        SellableItemWritePortMock.Verify(port => port.UpdateSellableItem(
            It.Is<SellableItemEntity>(item =>
                item.SellableItemID == "sellable-item-001" &&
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

    [Test]
    [DisplayName("Should commit only product write without calling sellable or gateway ports when metadata is unchanged")]
    public async Task ShouldCommitOnlyProductWriteWhenMetadataIsUnchanged()
    {
        // Given: Name and Description are identical between current and updated product.
        Request.UpdatedProduct.Name = Request.CurrentProduct.Name;
        Request.UpdatedProduct.Description = Request.CurrentProduct.Description;
        TransactionalWriteBatch? committedBatch = null;
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => committedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));

        // When: the product update is coordinated.
        Result<Unit> result = await UseCase.UpdateAsync(Request, CancellationToken.None);

        // Then: only ProductWriteOperation is committed and sellable/gateway ports are never invoked.
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(committedBatch, Is.Not.Null);
        Assert.That(committedBatch!.Operations, Has.Count.EqualTo(1));
        Assert.That(committedBatch.Operations, Does.Contain(ProductWriteOperationMock.Object));
        TransactionStoreMock.Verify(store => store.CommitAsync(committedBatch, CancellationToken.None), Times.Once);
        SellableItemPortMock.VerifyNoOtherCalls();
        SellableItemWritePortMock.VerifyNoOtherCalls();
        ProductUpdateWritePortMock.VerifyNoOtherCalls();
        TransactionStoreMock.VerifyNoOtherCalls();
        ProductWriteOperationMock.VerifyNoOtherCalls();
        SellableWriteOperationMock.VerifyNoOtherCalls();
    }
}
