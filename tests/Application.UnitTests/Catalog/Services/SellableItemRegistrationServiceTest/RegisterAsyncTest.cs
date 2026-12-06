using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Common.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Services.SellableItemRegistrationServiceTest;

[TestFixture]
[Category("Unit")]
public sealed class RegisterAsyncTest : GenericSellableItemRegistrationServiceTest
{
    [Test]
    [DisplayName("Should pass an active initial price to gateway and persistence")]
    public async Task ShouldPassActiveInitialPriceToGatewayAndPersistence()
    {
        // Given: a new sellable registration with an initial one-time price.
        TransactionalWriteBatch? committedBatch = null;
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), It.IsAny<CancellationToken>()))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => committedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));
        ProductEntity product = new()
        {
            ID = "product-registration-001",
            Name = "Registration product",
            Description = "Registration test product"
        };
        Money price = new(25m, CurrencyIsoCode.EUR);

        // When: the registration workflow is executed.
        Result<Unit> result = await Service.RegisterAsync(
            new SellableItemRegistrationRequest
            {
                GatewayProduct = product,
                ReferenceId = "reference-registration-001",
                Name = "Registration product",
                Type = SellableItemType.Product,
                Price = price,
                Kind = PriceKind.OneTime
            },
            CancellationToken.None);

        // Then: both gateway and persistence receive an active initial price.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected registration success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(committedBatch, Is.Not.Null, "Expected the transaction batch to be committed");
        ProductCreationWritePortMock.Verify(
            port => port.CreateProductInGatewayAsync(
                It.Is<ProductEntity>(entity => entity.ID == product.ID),
                It.Is<SellableItemPriceEntity>(entity =>
                    entity.IsActive &&
                    entity.Amount == price &&
                    entity.SellableItemID != string.Empty),
                CancellationToken.None),
            Times.Once,
            "Expected the gateway to receive an active initial price");
        SellableItemPriceWritePortMock.Verify(
            port => port.CreateSellableItemPrice(
                It.Is<SellableItemPriceEntity>(entity =>
                    entity.IsActive &&
                    entity.Amount == price &&
                    entity.SellableItemID != string.Empty)),
            Times.Once,
            "Expected persistence to receive an active initial price");
        SellableItemWritePortMock.Verify(
            port => port.CreateSellableItem(
                It.Is<SellableItemEntity>(entity =>
                    entity.IsActive &&
                    entity.ReferenceID == "reference-registration-001")),
            Times.Once,
            "Expected persistence to receive an active sellable item");
        TransactionStoreMock.Verify(
            store => store.CommitAsync(committedBatch!, CancellationToken.None),
            Times.Once,
            "Expected the transaction batch to be committed once");
        CurrentUserServiceMock.VerifyGet(
            service => service.UserId,
            Times.Exactly(4),
            "Expected the current user to be read for audit fields");
        ProductCreationWritePortMock.VerifyNoOtherCalls();
        SellableItemPriceWritePortMock.VerifyNoOtherCalls();
        SellableItemWritePortMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
        TransactionStoreMock.VerifyNoOtherCalls();
        TransactionOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should include additional write operations in the atomic batch")]
    public async Task ShouldIncludeAdditionalWriteOperationsInBatch()
    {
        // Given: an extra transactional write operation (such as Bundle creation).
        TransactionalWriteBatch? committedBatch = null;
        Mock<ITransactionalWriteOperation> extraOperationMock = new();
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), It.IsAny<CancellationToken>()))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => committedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));

        ProductEntity product = new()
        {
            ID = "bundle-registration-001",
            Name = "Registration bundle",
            Description = "Registration bundle"
        };

        // When: RegisterAsync is executed with additionalWriteOperations.
        Result<Unit> result = await Service.RegisterAsync(
            new SellableItemRegistrationRequest
            {
                GatewayProduct = product,
                ReferenceId = "bundle-registration-001",
                Name = "Registration bundle",
                Type = SellableItemType.Bundle,
                Price = new Money(15m, CurrencyIsoCode.EUR),
                Kind = PriceKind.OneTime,
                AdditionalWriteOperations = [extraOperationMock.Object]
            },
            CancellationToken.None);

        // Then: the committed batch includes the sellable item, price, and extra operation.
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(committedBatch, Is.Not.Null);
        Assert.That(committedBatch!.Operations, Has.Count.EqualTo(3));
        Assert.That(committedBatch.Operations, Contains.Item(extraOperationMock.Object));
    }

    [Test]
    [DisplayName("Should compensate gateway product with CancellationToken.None when CommitAsync fails")]
    public async Task ShouldCompensateGatewayWithCancellationTokenNoneWhenCommitFails()
    {
        // Given: Stripe succeeds, the caller passes a cancellable token, and DynamoDB CommitAsync fails.
        using CancellationTokenSource cts = new();
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(DomainErrors.GenericError));
        ProductCreationWritePortMock
            .Setup(port => port.DeleteProductInGatewayAsync(
                It.IsAny<ProductGatewayCreatedResponseModel>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        ProductEntity product = new()
        {
            ID = "product-compensation-001",
            Name = "Compensation product",
            Description = "Compensation test product"
        };

        // When: RegisterAsync fails at CommitAsync.
        Result<Unit> result = await Service.RegisterAsync(
            new SellableItemRegistrationRequest
            {
                GatewayProduct = product,
                ReferenceId = "reference-compensation-001",
                Name = "Compensation product",
                Type = SellableItemType.Bundle,
                Price = new Money(20m, CurrencyIsoCode.EUR),
                Kind = PriceKind.OneTime
            },
            cts.Token);

        // Then: persistence failure is returned and gateway compensation uses CancellationToken.None.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(DomainErrors.GenericError));
        ProductCreationWritePortMock.Verify(
            port => port.DeleteProductInGatewayAsync(
                It.Is<ProductGatewayCreatedResponseModel>(model =>
                    model.ProductGatewayID == "gateway-product-001" &&
                    model.ProductGatewayPriceID == "gateway-price-001"),
                CancellationToken.None),
            Times.Once);
    }
}
