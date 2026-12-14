using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.In;
using VibraHeka.Domain.Common.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.UseCases.RegisterSellableProductUseCaseTest;

[TestFixture]
[Category("Unit")]
public sealed class RegisterAsyncTest : GenericRegisterSellableProductUseCaseTest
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
        Result<Unit> result = await UseCase.RegisterAsync(
            new SellableItemRegistrationRequest
            {
                GatewayProduct = product,
                ProductType = ProductType.DigitalRecording,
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
                    entity.ReferenceID == "reference-registration-001" &&
                    entity.ProductType == ProductType.DigitalRecording)),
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
    [DisplayName("Should persist the subscription plan, sellable and recurring price in one atomic batch")]
    public async Task ShouldIncludeSubscriptionPlanSellableAndPriceInOneAtomicBatch()
    {
        // Given: a subscription plan write operation and recurring price details.
        TransactionalWriteBatch? committedBatch = null;
        Mock<ITransactionalWriteOperation> subscriptionPlanOperationMock = new();
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), It.IsAny<CancellationToken>()))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => committedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));

        ProductEntity product = new()
        {
            ID = "subscription-registration-001",
            Name = "Registration subscription",
            Description = "Registration subscription plan"
        };
        Money price = new(15m, CurrencyIsoCode.EUR);

        // When: all three local entities are submitted through RegisterAsync.
        Result<Unit> result = await UseCase.RegisterAsync(
            new SellableItemRegistrationRequest
            {
                GatewayProduct = product,
                ProductType = ProductType.SubscriptionPlan,
                ReferenceId = "subscription-registration-001",
                Name = "Registration subscription",
                Type = SellableItemType.SubscriptionPlan,
                Price = price,
                Kind = PriceKind.Recurring,
                Interval = BillingInterval.Monthly,
                AdditionalWriteOperations = [subscriptionPlanOperationMock.Object]
            },
            CancellationToken.None);

        // Then: the batch contains one operation each for the product, sellable item, and recurring price.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure with error '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(committedBatch, Is.Not.Null, "Expected the transaction batch to be committed");
        Assert.That(committedBatch!.Operations, Has.Count.EqualTo(3));
        Assert.That(committedBatch.Operations, Contains.Item(TransactionOperationMock.Object));
        Assert.That(committedBatch.Operations, Contains.Item(SellableItemPriceOperationMock.Object));
        Assert.That(committedBatch.Operations, Contains.Item(subscriptionPlanOperationMock.Object));
        SellableItemWritePortMock.Verify(
            port => port.CreateSellableItem(
                It.Is<SellableItemEntity>(item =>
                    item.ReferenceID == product.ID &&
                    item.ProductType == ProductType.SubscriptionPlan &&
                    item.Type == SellableItemType.SubscriptionPlan)),
            Times.Once);
        SellableItemPriceWritePortMock.Verify(
            port => port.CreateSellableItemPrice(
                It.Is<SellableItemPriceEntity>(entity =>
                    entity.Amount == price &&
                    entity.Kind == PriceKind.Recurring &&
                    entity.BillingInterval == BillingInterval.Monthly)),
            Times.Once);
        ProductCreationWritePortMock.Verify(
            port => port.CreateProductInGatewayAsync(
                It.Is<ProductEntity>(entity => entity.ID == product.ID),
                It.Is<SellableItemPriceEntity>(entity =>
                    entity.Amount == price &&
                    entity.Kind == PriceKind.Recurring &&
                    entity.BillingInterval == BillingInterval.Monthly),
                CancellationToken.None),
            Times.Once);
        TransactionStoreMock.Verify(
            store => store.CommitAsync(committedBatch, CancellationToken.None),
            Times.Once);
        ProductCreationWritePortMock.VerifyNoOtherCalls();
        SellableItemPriceWritePortMock.VerifyNoOtherCalls();
        SellableItemWritePortMock.VerifyNoOtherCalls();
        TransactionStoreMock.VerifyNoOtherCalls();
        TransactionOperationMock.VerifyNoOtherCalls();
        SellableItemPriceOperationMock.VerifyNoOtherCalls();
        subscriptionPlanOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should compensate gateway product with CancellationToken.None when CommitAsync fails")]
    public async Task ShouldCompensateGatewayWithCancellationTokenNoneWhenCommitFails()
    {
        // Given: the gateway succeeds and the atomic entity/sellable/price commit fails.
        using CancellationTokenSource cts = new();
        TransactionalWriteBatch? committedBatch = null;
        Mock<ITransactionalWriteOperation> productWriteOperationMock = new();
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), It.IsAny<CancellationToken>()))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => committedBatch = batch)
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
        Result<Unit> result = await UseCase.RegisterAsync(
            new SellableItemRegistrationRequest
            {
                GatewayProduct = product,
                ProductType = ProductType.Bundle,
                ReferenceId = "reference-compensation-001",
                Name = "Compensation product",
                Type = SellableItemType.Bundle,
                Price = new Money(20m, CurrencyIsoCode.EUR),
                Kind = PriceKind.OneTime,
                AdditionalWriteOperations = [productWriteOperationMock.Object]
            },
            cts.Token);

        // Then: the failed commit contains all three local writes and the gateway product is compensated.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with '{(result.IsSuccess ? "success" : result.Error)}'");
        Assert.That(result.Error, Is.EqualTo(DomainErrors.GenericError),
            $"Expected error '{DomainErrors.GenericError}' but got '{result.Error}'");
        Assert.That(committedBatch, Is.Not.Null, "Expected the failed transaction batch to be captured");
        Assert.That(committedBatch!.Operations, Has.Count.EqualTo(3));
        Assert.That(committedBatch.Operations, Contains.Item(TransactionOperationMock.Object));
        Assert.That(committedBatch.Operations, Contains.Item(SellableItemPriceOperationMock.Object));
        Assert.That(committedBatch.Operations, Contains.Item(productWriteOperationMock.Object));
        TransactionStoreMock.Verify(
            store => store.CommitAsync(committedBatch, cts.Token),
            Times.Once);
        ProductCreationWritePortMock.Verify(
            port => port.CreateProductInGatewayAsync(
                It.Is<ProductEntity>(entity => entity.ID == product.ID),
                It.Is<SellableItemPriceEntity>(price => price.Amount == new Money(20m, CurrencyIsoCode.EUR)),
                cts.Token),
            Times.Once);
        ProductCreationWritePortMock.Verify(
            port => port.DeleteProductInGatewayAsync(
                It.Is<ProductGatewayCreatedResponseModel>(model =>
                    model.ProductGatewayID == "gateway-product-001" &&
                    model.ProductGatewayPriceID == "gateway-price-001"),
                CancellationToken.None),
            Times.Once);
        SellableItemWritePortMock.Verify(
            port => port.CreateSellableItem(It.Is<SellableItemEntity>(item =>
                item.ReferenceID == "reference-compensation-001" &&
                item.ProductType == ProductType.Bundle)),
            Times.Once);
        SellableItemPriceWritePortMock.Verify(
            port => port.CreateSellableItemPrice(It.Is<SellableItemPriceEntity>(price =>
                price.Amount == new Money(20m, CurrencyIsoCode.EUR) &&
                price.Kind == PriceKind.OneTime)),
            Times.Once);
        TransactionStoreMock.VerifyNoOtherCalls();
        ProductCreationWritePortMock.VerifyNoOtherCalls();
        SellableItemWritePortMock.VerifyNoOtherCalls();
        SellableItemPriceWritePortMock.VerifyNoOtherCalls();
        TransactionOperationMock.VerifyNoOtherCalls();
        SellableItemPriceOperationMock.VerifyNoOtherCalls();
        productWriteOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should register a product through IRegisterSellableItemPort mapping recurring vs one-time type")]
    public async Task ShouldRegisterThroughSellableItemPort()
    {
        IRegisterSellableItemPort port = UseCase;
        ProductEntity eventEntity = new()
        {
            ID = "event-port-001",
            Name = "Port Event",
            Description = "Event description"
        };
        Money price = new(35m, CurrencyIsoCode.EUR);

        Result<Unit> result = await port.RegisterSellableItemAsync(
            eventEntity,
            ProductType.Event,
            price,
            PriceKind.OneTime,
            interval: null,
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        SellableItemWritePortMock.Verify(
            writePort => writePort.CreateSellableItem(It.Is<SellableItemEntity>(item =>
                item.ReferenceID == eventEntity.ID &&
                item.Name == eventEntity.Name &&
                item.ProductType == ProductType.Event &&
                item.Type == SellableItemType.Product)),
            Times.Once);
        SellableItemPriceWritePortMock.Verify(
            writePort => writePort.CreateSellableItemPrice(It.Is<SellableItemPriceEntity>(priceEntity =>
                priceEntity.Amount == price &&
                priceEntity.Kind == PriceKind.OneTime &&
                priceEntity.BillingInterval == null)),
            Times.Once);
        ProductCreationWritePortMock.Verify(
            writePort => writePort.CreateProductInGatewayAsync(
                eventEntity,
                It.Is<SellableItemPriceEntity>(p => p.Amount == price),
                CancellationToken.None),
            Times.Once);
        TransactionStoreMock.Verify(
            store => store.CommitAsync(
                It.Is<TransactionalWriteBatch>(batch => batch.Operations.Count == 2),
                CancellationToken.None),
            Times.Once);
    }
}
