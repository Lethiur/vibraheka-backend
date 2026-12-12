using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Commerce.Commands.CreateOrder;
using VibraHeka.Application.Commerce.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Commerce.Entities;
using VibraHeka.Domain.Commerce.Errors;
using VibraHeka.Domain.Payments.Entities;
using VibraHeka.Domain.Payments.Models;

namespace VibraHeka.Application.FunctionalTests.Commerce.Commands.CreateOrder;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class HandleTest : GenericCreateOrderFunctionalTest
{
    [SetUp]
    public override void SetUp()
    {
        base.SetUp();

        UserRepositoryMock
            .Setup(x => x.GetByIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildValidUserEntity()));

        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string id, CancellationToken _) =>
                Result.Success(BuildSellableItemEntityFor(id)));

        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string id, CancellationToken _) =>
                Result.Success(BuildSellableItemPriceEntityFor(
                    id,
                    id switch
                    {
                        FakeSellableItemPriceIdA => FakeSellableItemIdA,
                        FakeSellableItemPriceIdB => FakeSellableItemIdB,
                        _ => id
                    })));

        PaymentsPortMock
            .Setup(x => x.StartPaymentProcessAsync(It.IsAny<CheckoutOrderModel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildValidPaymentAttemptEntity()));

        OrderWritePortMock
            .Setup(x => x.CreateOrder(It.IsAny<Domain.Commerce.Entities.OrderEntity>()))
            .Returns(TransactWriteOpMock.Object);

        OrderLineWritePortMock
            .Setup(x => x.CreateOrderLine(It.IsAny<Domain.Commerce.Entities.OrderLineEntity>()))
            .Returns(TransactWriteOpMock.Object);

        PaymentAttemptWritePortMock
            .Setup(x => x.CreatePaymentAttempt(It.IsAny<PaymentAttemptEntity>()))
            .Returns(TransactWriteOpMock.Object);

        AtomicWriteStoreMock
            .Setup(x => x.CommitAsync(It.IsAny<TransactionalWriteBatch>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));
    }

    [Test]
    [DisplayName("Full pipeline: should process two order lines and call CreateOrderLine twice")]
    public async Task ShouldCallCreateOrderLineTwiceForCommandWithTwoLines()
    {
        // Given: a command with two distinct order lines
        CreateOrderCommand command = BuildCommandWithTwoLines();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the handler succeeds and CreateOrderLine is called once per line
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure with error: '{(result.IsSuccess ? "N/A" : result.Error)}'");

        OrderLineWritePortMock.Verify(
            x => x.CreateOrderLine(It.Is<Domain.Commerce.Entities.OrderLineEntity>(l =>
                l.SellableItemID == FakeSellableItemIdA)),
            Times.Once,
            $"Expected CreateOrderLine called once for SellableItemID='{FakeSellableItemIdA}'");

        OrderLineWritePortMock.Verify(
            x => x.CreateOrderLine(It.Is<Domain.Commerce.Entities.OrderLineEntity>(l =>
                l.SellableItemID == FakeSellableItemIdB)),
            Times.Once,
            $"Expected CreateOrderLine called once for SellableItemID='{FakeSellableItemIdB}'");
    }

    [Test]
    [DisplayName("Full pipeline: should call GetSellableItemByIdAsync once per order line")]
    public async Task ShouldCallGetSellableItemByIdAsyncOncePerOrderLine()
    {
        // Given: a command with two order lines
        CreateOrderCommand command = BuildCommandWithTwoLines();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: GetSellableItemByIdAsync is called exactly twice (once per line)
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure: '{(result.IsSuccess ? "N/A" : result.Error)}'");

        SellableItemPortMock.Verify(
            x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemIdA),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once,
            $"Expected GetSellableItemByIdAsync called once for id='{FakeSellableItemIdA}'");

        SellableItemPortMock.Verify(
            x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemIdB),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once,
            $"Expected GetSellableItemByIdAsync called once for id='{FakeSellableItemIdB}'");
    }

    [Test]
    [DisplayName("Full pipeline: should reject mixed-currency carts before payment and persistence")]
    public async Task ShouldRejectMixedCurrencyCartBeforePaymentAndPersistence()
    {
        // Given: two valid lines whose prices use different currencies.
        SellableItemPriceEntity euroPrice =
            BuildSellableItemPriceEntityFor(FakeSellableItemPriceIdA, FakeSellableItemIdA);
        euroPrice.Amount = new Money(10m, CurrencyIsoCode.EUR);
        SellableItemPriceEntity dollarPrice =
            BuildSellableItemPriceEntityFor(FakeSellableItemPriceIdB, FakeSellableItemIdB);
        dollarPrice.Amount = new Money(10m, CurrencyIsoCode.USD);
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(euroPrice));
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceIdB),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(dollarPrice));

        // When: the functional handler pipeline processes the cart.
        Result<OrderCheckoutModel> result =
            await Handler.Handle(BuildCommandWithTwoLines(), CancellationToken.None);

        // Then: mixed currencies fail before payment or persistence side effects.
        Assert.That(result.IsFailure, Is.True,
            $"Expected mixed-currency cart failure but got '{(result.IsSuccess ? "success" : result.Error)}'");
        Assert.That(result.Error, Is.EqualTo(CommerceErrors.InvalidOrderLines),
            $"Expected '{CommerceErrors.InvalidOrderLines}' but got '{result.Error}'");
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Full pipeline: should expand bundle components by the requested quantity")]
    public async Task ShouldExpandBundleComponentsByRequestedQuantity()
    {
        // Given: a bundle sellable with one component type and a quantity of two.
        OrderLineEntity? capturedLine = null;
        CurrencyIsoCode expectedCurrency = CurrencyIsoCode.USD;
        ProductReference[] expectedReferences = [new(ProductType.Event, "event-001")];
        SellableItemEntity bundleSellable = BuildSellableItemEntityFor(FakeSellableItemIdA);
        bundleSellable.Type = SellableItemType.Bundle;
        bundleSellable.ReferenceID = FakeSellableItemIdA;
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(bundleSellable));
        BundleRegistryPortMock
            .Setup(x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeSellableItemIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildBundleEntity()));
        SellableItemPortMock
            .Setup(x => x.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references =>
                    references.SequenceEqual(expectedReferences)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity
                {
                    SellableItemID = "event-001",
                    ReferenceID = "event-001",
                    ProductType = ProductType.Event,
                    Name = "Bundle component",
                    IsActive = true
                }
            ]));
        SellableItemPriceEntity bundlePrice =
            BuildSellableItemPriceEntityFor(FakeSellableItemPriceIdA, FakeSellableItemIdA);
        bundlePrice.Amount = new Money(12m, CurrencyIsoCode.USD);
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(bundlePrice));
        OrderLineWritePortMock
            .Setup(x => x.CreateOrderLine(It.IsAny<OrderLineEntity>()))
            .Callback<OrderLineEntity>(line => capturedLine = line)
            .Returns(TransactWriteOpMock.Object);
        CreateOrderCommand command = BuildCommandWithOneLine();
        command.dto.OrderLines[0].Quantity = 2;

        // When: the functional handler pipeline processes the order.
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the persisted line contains the expanded component quantity.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected successful bundle checkout but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(capturedLine, Is.Not.Null, "Expected a bundle line to be persisted");
        Assert.That(capturedLine!.Components.Single().Quantity, Is.EqualTo(4),
            $"Expected component quantity 4 but got {capturedLine.Components.Single().Quantity}");
        Assert.That(capturedLine.Components.Single().AllocatedAmount.CurrencyCode,
            Is.EqualTo(expectedCurrency),
            $"Expected allocated amount currency '{expectedCurrency}' but got " +
            $"'{capturedLine.Components.Single().AllocatedAmount.CurrencyCode}'");
        SellableItemPortMock.Verify(
            x => x.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references =>
                    references.SequenceEqual(expectedReferences)),
                CancellationToken.None),
            Times.Once,
            "Expected one batch component lookup for reference 'event-001'");
    }

    [Test]
    [DisplayName("Full pipeline: should reject a price belonging to another sellable item")]
    public async Task ShouldRejectPriceFromAnotherSellableItem()
    {
        // Given: the selected price belongs to a different sellable item.
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildSellableItemPriceEntityFor(
                FakeSellableItemPriceIdA, FakeSellableItemIdB)));
        CreateOrderCommand command = BuildCommandWithOneLine();

        // When: checkout validates the order line relationship.
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the line is rejected and no payment or persistence side effect occurs.
        Assert.That(result.IsFailure, Is.True, "Expected checkout to reject an unrelated price");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemPriceNotFound),
            $"Expected a price relationship failure but got '{result.Error}'");
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Full pipeline: should reject an inactive selected price without side effects")]
    public async Task ShouldRejectInactiveSelectedPriceWithoutSideEffects()
    {
        // Given: the selected price belongs to the item but is inactive.
        SellableItemPriceEntity inactivePrice =
            BuildSellableItemPriceEntityFor(FakeSellableItemPriceIdA, FakeSellableItemIdA);
        inactivePrice.IsActive = false;
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(inactivePrice));
        CreateOrderCommand command = BuildCommandWithOneLine();

        // When: checkout validates the selected price.
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the inactive price is rejected before payment or persistence begins.
        Assert.That(result.IsFailure, Is.True, "Expected checkout to reject an inactive price");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemPriceNotFound),
            $"Expected '{CatalogErrors.SellableItemPriceNotFound}' but got '{result.Error}'");
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Full pipeline: should reject an inactive sellable item without side effects")]
    public async Task ShouldRejectInactiveSellableItemWithoutSideEffects()
    {
        // Given: the sellable item exists but is inactive.
        SellableItemEntity inactiveItem = BuildSellableItemEntityFor(FakeSellableItemIdA);
        inactiveItem.IsActive = false;
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(inactiveItem));
        CreateOrderCommand command = BuildCommandWithOneLine();

        // When: checkout validates the order line.
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: checkout fails with CAT-001 before price lookup, payment, or persistence.
        Assert.That(result.IsFailure, Is.True, "Expected checkout to reject an inactive sellable item");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound),
            $"Expected '{CatalogErrors.SellableItemNotFound}' but got '{result.Error}'");
        SellableItemPricePortMock.VerifyNoOtherCalls();
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Full pipeline: should reject an inactive bundle and inactive bundle components without side effects")]
    public async Task ShouldRejectInactiveBundleWithoutSideEffects()
    {
        // Given: an active sellable pointing to an inactive bundle.
        SellableItemEntity bundleSellable = BuildSellableItemEntityFor(FakeSellableItemIdA);
        bundleSellable.Type = SellableItemType.Bundle;
        bundleSellable.ReferenceID = FakeSellableItemIdA;
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(bundleSellable));
        BundleEntity inactiveBundle = BuildBundleEntity();
        inactiveBundle.IsActive = false;
        BundleRegistryPortMock
            .Setup(x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeSellableItemIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(inactiveBundle));

        // When: checkout runs.
        Result<OrderCheckoutModel> result = await Handler.Handle(BuildCommandWithOneLine(), CancellationToken.None);

        // Then: checkout rejects the inactive bundle with CAT-018 and stops before payment/persistence.
        Assert.That(result.IsFailure, Is.True, "Expected checkout to reject an inactive bundle");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.BundleNotFound),
            $"Expected '{CatalogErrors.BundleNotFound}' but got '{result.Error}'");
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Full pipeline: should return CO-007 when payment initiation fails for multi-line order")]
    public async Task ShouldReturnCo007WhenPaymentFailsForMultiLineOrder()
    {
        // Given: a two-line order but payments port fails
        PaymentsPortMock
            .Setup(x => x.StartPaymentProcessAsync(It.IsAny<CheckoutOrderModel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PaymentAttemptEntity>(CommerceErrors.OrderPlacementFailed));

        CreateOrderCommand command = BuildCommandWithTwoLines();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: handler returns CO-007 and does not commit the batch
        Assert.That(result.IsFailure, Is.True,
            "Expected failure when payment initiation fails for a multi-line order");
        Assert.That(result.Error, Is.EqualTo(CommerceErrors.OrderPlacementFailed),
            $"Expected '{CommerceErrors.OrderPlacementFailed}' but got '{result.Error}'");

        AtomicWriteStoreMock.Verify(
            x => x.CommitAsync(
                It.Is<TransactionalWriteBatch>(b => b.IdempotencyKey == FakeIdempotencyKey),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Never,
            "Expected CommitAsync never called when payment initiation fails");

        AtomicWriteStoreMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Full pipeline: should return CO-004 when GetSellableItemPriceById fails for the second line")]
    public async Task ShouldReturnCo004WhenPricePortFailsForSecondLine()
    {
        // Given: price port succeeds for first item but fails for the second
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceIdA),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildSellableItemPriceEntityFor(FakeSellableItemPriceIdA, FakeSellableItemIdA)));

        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceIdB),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Domain.Catalog.Entities.SellableItemPriceEntity>(CommerceErrors.FailedToOperateWithOrderLines));

        CreateOrderCommand command = BuildCommandWithTwoLines();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the handler returns failure with CO-004
        Assert.That(result.IsFailure, Is.True,
            "Expected failure when price port fails for the second line");
        Assert.That(result.Error, Is.EqualTo(CommerceErrors.FailedToOperateWithOrderLines),
            $"Expected '{CommerceErrors.FailedToOperateWithOrderLines}' but got '{result.Error}'");

        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Full pipeline: should return CheckoutURL from payment attempt entity after successful order")]
    public async Task ShouldReturnCheckoutUrlFromPaymentAttemptEntity()
    {
        // Given: a valid single-line command and the payment port returns a known CheckoutURL
        string expectedCheckoutUrl = "https://checkout.stripe.com/pay/ft_unique_session";
        PaymentAttemptEntity paymentAttempt = new()
        {
            PaymentAttemptID = Guid.NewGuid().ToString(),
            PaymentGatewayCheckoutURL = expectedCheckoutUrl,
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(23)
        };

        PaymentsPortMock
            .Setup(x => x.StartPaymentProcessAsync(It.IsAny<CheckoutOrderModel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(paymentAttempt));

        CreateOrderCommand command = BuildCommandWithOneLine();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the response CheckoutURL matches the payment attempt entity URL
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure: '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.CheckoutURL, Is.EqualTo(expectedCheckoutUrl),
            $"Expected CheckoutURL='{expectedCheckoutUrl}' but got '{result.Value.CheckoutURL}'");
    }
}


