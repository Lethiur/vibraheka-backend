using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Catalog.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Services.CatalogProductSyncServiceTest;

[TestFixture]
[Category("Unit")]
public sealed class UpdateAsyncGatewayFailureTest : GenericCatalogProductSyncServiceTest
{
    [Test]
    [DisplayName("Should not commit local changes when the gateway product update fails")]
    public async Task ShouldNotCommitWhenGatewayProductUpdateFails()
    {
        // Given: the gateway rejects the update.
        ProductUpdateWritePortMock
            .Setup(port => port.UpdateProductInGatewayAsync(
                "gateway-product-001", "New name", "New description", CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>("GATEWAY-ERROR"));

        // When: the product update is coordinated.
        Result<Unit> result = await Service.UpdateAsync(Request, CancellationToken.None);

        // Then: local persistence does not run and the domain gateway error is returned.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with value: '{(result.IsSuccess ? result.Value : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToUpdateProduct),
            $"Expected '{CatalogErrors.FailedToUpdateProduct}' but got '{result.Error}'");
        ProductUpdateWritePortMock.Verify(port => port.UpdateProductInGatewayAsync(
            "gateway-product-001", "New name", "New description", CancellationToken.None), Times.Once);
        SellableItemWritePortMock.Verify(port => port.UpdateSellableItem(
            It.Is<VibraHeka.Domain.Catalog.Entities.SellableItemEntity>(item =>
                item.Name == "New name" &&
                item.LastModifiedBy == "admin-user-001")), Times.Once);
        TransactionStoreMock.VerifyNoOtherCalls();
        SellableItemWritePortMock.VerifyNoOtherCalls();
        SellableItemPortMock.Verify(port => port.GetSellableItemByProductReferenceAsync(
            Request.ProductReference, CancellationToken.None), Times.Once);
        SellableItemPortMock.VerifyNoOtherCalls();
        ProductUpdateWritePortMock.VerifyNoOtherCalls();
        ProductWriteOperationMock.VerifyNoOtherCalls();
        SellableWriteOperationMock.VerifyNoOtherCalls();
    }
}
