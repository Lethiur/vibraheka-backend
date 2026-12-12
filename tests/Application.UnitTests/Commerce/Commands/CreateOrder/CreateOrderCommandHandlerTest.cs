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
using VibraHeka.Domain.Common.Errors;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Payments.Entities;
using VibraHeka.Domain.Payments.Models;

namespace VibraHeka.Application.UnitTests.Commerce.Commands.CreateOrder;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class CreateOrderCommandHandlerTest : GenericCreateOrderTest
{
    [SetUp]
    public override void SetUp()
    {
        base.SetUp();

        // Default happy-path setup shared across tests
        UserRepositoryMock
            .Setup(x => x.GetByIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildValidUserEntity()));

        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildValidSellableItemEntity()));

        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildValidSellableItemPriceEntity()));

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

    #region Happy Path

    [Test]
    [DisplayName("Should return success with CheckoutURL when all ports succeed and transaction commits")]
    public async Task ShouldReturnSuccessWithCheckoutUrlWhenAllPortsSucceed()
    {
        // Given: all mocks configured for happy path (in SetUp)
        CreateOrderCommand command = BuildValidCommand();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: result is success with a non-empty CheckoutURL
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure with error: '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.CheckoutURL, Is.Not.Null.And.Not.Empty,
            $"Expected non-empty CheckoutURL but got: '{result.Value.CheckoutURL}'");
    }

    [Test]
    [DisplayName("Should call CommitAsync with the correct IdempotencyKey from the command")]
    public async Task ShouldCallCommitAsyncWithCorrectIdempotencyKey()
    {
        // Given: a command with a specific idempotency key
        string expectedKey = "idem-test-verify-key";
        CreateOrderCommand command = BuildValidCommand(idempotencyKey: expectedKey);

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: CommitAsync is called once with a batch whose IdempotencyKey matches the command
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure: '{(result.IsSuccess ? "N/A" : result.Error)}'");

        AtomicWriteStoreMock.Verify(
            x => x.CommitAsync(
                It.Is<TransactionalWriteBatch>(b => b.IdempotencyKey == expectedKey),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once,
            $"Expected CommitAsync called once with IdempotencyKey='{expectedKey}'");
    }

    [Test]
    [DisplayName("Should add CreateOrder, CreateOrderLine and CreatePaymentAttempt to the batch")]
    public async Task ShouldAddAllWriteOperationsToBatch()
    {
        // Given: a valid command (mocks from SetUp)
        CreateOrderCommand command = BuildValidCommand();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: each write-port method is called once
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure: '{(result.IsSuccess ? "N/A" : result.Error)}'");

        OrderWritePortMock.Verify(
            x => x.CreateOrder(It.Is<Domain.Commerce.Entities.OrderEntity>(o => o.UserID == FakeUserId)),
            Times.Once,
            "Expected CreateOrder called once with an entity bearing the correct UserId");

        OrderLineWritePortMock.Verify(
            x => x.CreateOrderLine(It.Is<Domain.Commerce.Entities.OrderLineEntity>(l =>
                l.SellableItemID == FakeSellableItemId)),
            Times.Once,
            "Expected CreateOrderLine called once per order line in the command");

        PaymentAttemptWritePortMock.Verify(
            x => x.CreatePaymentAttempt(It.Is<PaymentAttemptEntity>(p =>
                p.OrderId != string.Empty && p.UserId == FakeUserId)),
            Times.Once,
            "Expected CreatePaymentAttempt called once with the linked payment attempt entity");
    }

    [Test]
    [DisplayName("Should call StartPaymentProcessAsync with CustomerID from the user entity")]
    public async Task ShouldCallStartPaymentProcessAsyncWithCustomerIdFromUserEntity()
    {
        // Given: a valid command and user entity with a known CustomerID
        CreateOrderCommand command = BuildValidCommand();
        UserEntity user = BuildValidUserEntity();

        UserRepositoryMock
            .Setup(x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeUserId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(user));

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: StartPaymentProcessAsync called with the CustomerID from the user
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got: '{(result.IsSuccess ? "N/A" : result.Error)}'");

        PaymentsPortMock.Verify(
            x => x.StartPaymentProcessAsync(
                It.Is<CheckoutOrderModel>(m => m.CustomerID == FakeCustomerId),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once,
            $"Expected StartPaymentProcessAsync called with CustomerID='{FakeCustomerId}'");
    }

    #endregion

    [Test]
    [DisplayName("Should persist expanded bundle components with checkout quantity")]
    public async Task ShouldPersistExpandedBundleComponentsWithCheckoutQuantity()
    {
        // Given: the selected sellable item is a bundle containing heterogeneous components.
        OrderLineEntity? capturedLine = null;
        CurrencyIsoCode expectedCurrency = CurrencyIsoCode.USD;
        ProductReference[] expectedReferences =
        [
            new(ProductType.DigitalRecording, "shared-component-001"),
            new(ProductType.Therapy, "shared-component-001")
        ];
        SellableItemEntity bundleSellable = BuildValidSellableItemEntity();
        bundleSellable.ReferenceID = FakeSellableItemId;
        bundleSellable.Type = SellableItemType.Bundle;

        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(bundleSellable));
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(CreatePrice(
                FakeSellableItemPriceId,
                FakeSellableItemId,
                10m,
                CurrencyIsoCode.USD)));
        BundleEntity bundle = new()
        {
            BundleID = FakeSellableItemId,
            IsActive = true,
            Items =
            [
                new BundleItemEntity
                {
                    ReferenceID = "shared-component-001",
                    ProductType = ProductType.DigitalRecording,
                    Quantity = 2
                },
                new BundleItemEntity
                {
                    ReferenceID = "shared-component-001",
                    ProductType = ProductType.Therapy,
                    Quantity = 3
                }
            ]
        };

        BundleRegistryPortMock
            .Setup(x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(bundle));
        SellableItemPortMock
            .Setup(x => x.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references =>
                    references.SequenceEqual(expectedReferences)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity
                {
                    SellableItemID = "recording-sellable-001",
                    ReferenceID = "shared-component-001",
                    ProductType = ProductType.DigitalRecording,
                    Name = "Test recording",
                    IsActive = true
                },
                new SellableItemEntity
                {
                    SellableItemID = "therapy-sellable-001",
                    ReferenceID = "shared-component-001",
                    ProductType = ProductType.Therapy,
                    Name = "Test therapy",
                    IsActive = true
                }
            ]));

        OrderLineWritePortMock
            .Setup(x => x.CreateOrderLine(It.IsAny<OrderLineEntity>()))
            .Callback<OrderLineEntity>(line => capturedLine = line)
            .Returns(TransactWriteOpMock.Object);

        CreateOrderCommand command = BuildValidCommand();
        command.dto.OrderLines[0].Quantity = 4;

        // When: checkout creates the order.
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: each component quantity is expanded by the purchased bundle quantity.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected successful bundle checkout but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(capturedLine, Is.Not.Null, "Expected the bundle order line to be persisted");
        Assert.That(capturedLine!.Components, Has.Exactly(2).Items,
            $"Expected two persisted components but got {capturedLine.Components.Count}");
        Assert.That(capturedLine.Components.Single(component =>
                component.ProductTypeSnapshot == ProductType.DigitalRecording).Quantity,
            Is.EqualTo(8), "Expected recording quantity 2 x bundle quantity 4");
        Assert.That(capturedLine.Components.Single(component =>
                component.ProductTypeSnapshot == ProductType.Therapy).Quantity,
            Is.EqualTo(12), "Expected therapy quantity 3 x bundle quantity 4");
        Assert.That(
            capturedLine.Components.All(component => component.AllocatedAmount.CurrencyCode == expectedCurrency),
            Is.True,
            $"Expected every allocated amount currency to be '{expectedCurrency}'");

        BundleRegistryPortMock.Verify(
            x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once,
            $"Expected bundle '{FakeSellableItemId}' to be loaded once");
        SellableItemPortMock.Verify(
            x => x.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references =>
                    references.SequenceEqual(expectedReferences)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected one batch component lookup for the bundle references");
    }

    [Test]
    [DisplayName("Should preserve bundle component order and deduplicate references in one batch")]
    public async Task ShouldLoadUniqueBundleReferencesInOneBatchAndPreserveSnapshots()
    {
        // Given: two bundle lines share one component and each has a distinct component.
        CreateOrderCommand command = BuildValidCommand();
        command.dto.OrderLines = new[]
        {
            command.dto.OrderLines[0],
            new CreateOrderLineDTO
            {
                SellableItemID = "bundle-002",
                SellableItemPriceID = "price-002",
                Quantity = 2
            }
        };
        ProductReference[] expectedReferences =
        [
            new(ProductType.DigitalRecording, "shared"),
            new(ProductType.DigitalRecording, "first"),
            new(ProductType.DigitalRecording, "second")
        ];
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(CreateBundleSellable(FakeSellableItemId)));
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == "bundle-002"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(CreateBundleSellable("bundle-002")));
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(CreatePrice(FakeSellableItemPriceId, FakeSellableItemId, 10m)));
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == "price-002"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(CreatePrice("price-002", "bundle-002", 20m)));
        BundleRegistryPortMock
            .Setup(x => x.GetByIdAsync(It.Is<string>(id => id == FakeSellableItemId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new BundleEntity
            {
                BundleID = FakeSellableItemId,
                IsActive = true,
                Items =
                [
                    new BundleItemEntity { ReferenceID = "shared", ProductType = ProductType.DigitalRecording, Quantity = 1 },
                    new BundleItemEntity { ReferenceID = "first", ProductType = ProductType.DigitalRecording, Quantity = 2 }
                ]
            }));
        BundleRegistryPortMock
            .Setup(x => x.GetByIdAsync(It.Is<string>(id => id == "bundle-002"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new BundleEntity
            {
                BundleID = "bundle-002",
                IsActive = true,
                Items =
                [
                    new BundleItemEntity { ReferenceID = "shared", ProductType = ProductType.DigitalRecording, Quantity = 3 },
                    new BundleItemEntity { ReferenceID = "second", ProductType = ProductType.DigitalRecording, Quantity = 1 }
                ]
            }));
        SellableItemPortMock
            .Setup(x => x.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references =>
                    references.SequenceEqual(expectedReferences)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity { ReferenceID = "shared", ProductType = ProductType.DigitalRecording, Name = "Shared snapshot", IsActive = true },
                new SellableItemEntity { ReferenceID = "first", ProductType = ProductType.DigitalRecording, Name = "First snapshot", IsActive = true },
                new SellableItemEntity { ReferenceID = "second", ProductType = ProductType.DigitalRecording, Name = "Second snapshot", IsActive = true }
            ]));
        List<OrderLineEntity> capturedLines = [];
        OrderLineWritePortMock
            .Setup(x => x.CreateOrderLine(It.IsAny<OrderLineEntity>()))
            .Callback<OrderLineEntity>(line => capturedLines.Add(line))
            .Returns(TransactWriteOpMock.Object);

        // When: checkout processes both bundle lines.
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: one ordered batch is used and each line keeps its own snapshots and multiplied quantities.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected successful checkout but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(capturedLines[0].Components.Select(component => component.ReferenceID),
            Is.EqualTo(["shared", "first"]), "Expected the first bundle component order");
        Assert.That(capturedLines[1].Components.Select(component => component.ReferenceID),
            Is.EqualTo(["shared", "second"]), "Expected the second bundle component order");
        Assert.That(
            capturedLines[0].Components[0].Quantity,
            Is.EqualTo(1),
            $"Expected first bundle shared component quantity to be 1 but got {capturedLines[0].Components[0].Quantity}");
        Assert.That(
            capturedLines[1].Components[0].Quantity,
            Is.EqualTo(6),
            $"Expected second bundle shared component quantity to be 6 but got {capturedLines[1].Components[0].Quantity}");
        SellableItemPortMock.Verify(
            x => x.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references =>
                    references.SequenceEqual(expectedReferences)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected exactly one batch request for all unique references");
    }

    [Test]
    [DisplayName("Should not pay or persist when the component batch fails")]
    public async Task ShouldStopBeforePaymentWhenComponentBatchFails()
    {
        // Given: a bundle whose component batch cannot be loaded.
        SellableItemEntity bundle = CreateBundleSellable(FakeSellableItemId);
        SellableItemPortMock.Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(bundle));
        BundleRegistryPortMock.Setup(x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildBundleEntity()));
        SellableItemPortMock.Setup(x => x.GetSellableItemsByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyCollection<SellableItemEntity>>("BATCH-ERROR"));

        // When: checkout is executed.
        Result<OrderCheckoutModel> result = await Handler.Handle(BuildValidCommand(), CancellationToken.None);

        // Then: payment and persistence are not reached.
        Assert.That(result.IsFailure, Is.True, "Expected component batch failure");
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should stop before payment or persistence when a component reference is missing")]
    public async Task ShouldStopBeforePaymentWhenComponentReferenceIsMissing()
    {
        // Given: the batch succeeds but omits a required component.
        SellableItemEntity bundle = CreateBundleSellable(FakeSellableItemId);
        SellableItemPortMock.Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(bundle));
        BundleRegistryPortMock.Setup(x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildBundleEntity()));
        SellableItemPortMock.Setup(x => x.GetSellableItemsByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>([]));

        // When: checkout is executed.
        Result<OrderCheckoutModel> result = await Handler.Handle(BuildValidCommand(), CancellationToken.None);

        // Then: the missing reference prevents all side effects after catalog loading.
        Assert.That(result.IsFailure, Is.True, "Expected missing component failure");
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should reject an inactive sellable item before payment and persistence")]
    public async Task ShouldRejectInactiveSellableItemBeforePaymentAndPersistence()
    {
        // Given: the requested sellable item is inactive.
        SellableItemEntity inactiveItem = BuildValidSellableItemEntity();
        inactiveItem.IsActive = false;
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(inactiveItem));

        // When: checkout is executed.
        Result<OrderCheckoutModel> result = await Handler.Handle(BuildValidCommand(), CancellationToken.None);

        // Then: checkout fails with CAT-001 and performs no price lookup, payment or commit.
        Assert.That(result.IsFailure, Is.True, "Expected inactive sellable item to fail");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound),
            $"Expected '{CatalogErrors.SellableItemNotFound}' but got '{result.Error}'");
        SellableItemPricePortMock.VerifyNoOtherCalls();
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should reject an inactive bundle before payment and persistence")]
    public async Task ShouldRejectInactiveBundleBeforePaymentAndPersistence()
    {
        // Given: the sellable item is an active bundle entry, but the bundle aggregate is inactive.
        SellableItemEntity bundleSellable = CreateBundleSellable(FakeSellableItemId);
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(bundleSellable));
        BundleEntity inactiveBundle = BuildBundleEntity();
        inactiveBundle.IsActive = false;
        BundleRegistryPortMock
            .Setup(x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(inactiveBundle));

        // When: checkout is executed.
        Result<OrderCheckoutModel> result = await Handler.Handle(BuildValidCommand(), CancellationToken.None);

        // Then: checkout fails with CAT-018 and performs no payment or commit.
        Assert.That(result.IsFailure, Is.True, "Expected inactive bundle to fail");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.BundleNotFound),
            $"Expected '{CatalogErrors.BundleNotFound}' but got '{result.Error}'");
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should reject a bundle when a resolved component is inactive")]
    public async Task ShouldRejectBundleWithInactiveComponentBeforePaymentAndPersistence()
    {
        // Given: the bundle is active, but one of its resolved components is inactive.
        SellableItemEntity bundleSellable = CreateBundleSellable(FakeSellableItemId);
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(bundleSellable));
        BundleRegistryPortMock
            .Setup(x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeSellableItemId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(BuildBundleEntity()));
        SellableItemPortMock
            .Setup(x => x.GetSellableItemsByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity
                {
                    SellableItemID = "recording-sellable-001",
                    ReferenceID = "recording-001",
                    ProductType = ProductType.DigitalRecording,
                    Name = "Active recording",
                    IsActive = true
                },
                new SellableItemEntity
                {
                    SellableItemID = "therapy-sellable-001",
                    ReferenceID = "therapy-001",
                    ProductType = ProductType.Therapy,
                    Name = "Inactive therapy",
                    IsActive = false
                }
            ]));

        // When: checkout is executed.
        Result<OrderCheckoutModel> result = await Handler.Handle(BuildValidCommand(), CancellationToken.None);

        // Then: checkout fails with CAT-001 before payment or persistence.
        Assert.That(result.IsFailure, Is.True, "Expected inactive bundle component to fail");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound),
            $"Expected '{CatalogErrors.SellableItemNotFound}' but got '{result.Error}'");
        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should not request a component batch for an order without bundles")]
    public async Task ShouldNotLoadComponentBatchWhenOrderHasNoBundles()
    {
        // Given: the default command contains only a normal product.
        // When: checkout is executed.
        Result<OrderCheckoutModel> result = await Handler.Handle(BuildValidCommand(), CancellationToken.None);

        // Then: checkout succeeds without a component batch call.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected successful checkout but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        SellableItemPortMock.Verify(
            x => x.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references => references.Count == 0),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Never,
            "Expected no component batch request for a product-only order");
    }

    [Test]
    [DisplayName("Should reject mixed-currency carts before payment and persistence")]
    public async Task ShouldRejectMixedCurrencyCartBeforePaymentAndPersistence()
    {
        // Given: two otherwise valid order lines priced in different currencies.
        CreateOrderCommand command = BuildValidCommand();
        command.dto.OrderLines =
        [
            command.dto.OrderLines[0],
            new CreateOrderLineDTO
            {
                SellableItemID = "item-002",
                SellableItemPriceID = "price-002",
                Quantity = 1
            }
        ];
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == "item-002"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "item-002",
                Name = "Second product",
                IsActive = true
            }));
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(CreatePrice(
                FakeSellableItemPriceId, FakeSellableItemId, 10m, CurrencyIsoCode.EUR)));
        SellableItemPricePortMock
            .Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == "price-002"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(CreatePrice(
                "price-002", "item-002", 10m, CurrencyIsoCode.USD)));

        // When: the handler processes the cart.
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the cart is rejected before payment or any persistence operation.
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
    [DisplayName("Should calculate totals and payment amount from unit price times quantity")]
    public async Task ShouldCalculateTotalsAndPaymentAmountFromQuantity()
    {
        // Given: two normal products with quantities greater than one and known prices.
        CreateOrderCommand command = BuildValidCommand();
        command.dto.OrderLines[0].Quantity = 3;
        command.dto.OrderLines = new[]
        {
            command.dto.OrderLines[0],
            new CreateOrderLineDTO
            {
                SellableItemID = "item-002",
                SellableItemPriceID = "price-002",
                Quantity = 2
            }
        };
        SellableItemPortMock.Setup(x => x.GetSellableItemByIdAsync(
                It.Is<string>(id => id == "item-002"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "item-002",
                ReferenceID = "item-002",
                Name = "Second product",
                IsActive = true
            }));
        SellableItemPricePortMock.Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == FakeSellableItemPriceId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(CreatePrice(FakeSellableItemPriceId, FakeSellableItemId, 10m)));
        SellableItemPricePortMock.Setup(x => x.GetSellableItemPriceById(
                It.Is<string>(id => id == "price-002"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(CreatePrice("price-002", "item-002", 7m)));
        PaymentAttemptEntity paymentAttempt = BuildValidPaymentAttemptEntity();
        OrderEntity capturedOrder = default!;
        OrderWritePortMock.Setup(x => x.CreateOrder(It.IsAny<OrderEntity>()))
            .Callback<OrderEntity>(entity => capturedOrder = entity)
            .Returns(TransactWriteOpMock.Object);
        PaymentsPortMock.Setup(x => x.StartPaymentProcessAsync(
                It.IsAny<CheckoutOrderModel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(paymentAttempt));

        // When: checkout is executed.
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: line, order and payment totals all agree.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected successful checkout but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(paymentAttempt.Amount.Amount, Is.EqualTo(44m));
        Assert.That(capturedOrder.Subtotal.Amount, Is.EqualTo(44m));
        Assert.That(capturedOrder.Total.Amount, Is.EqualTo(44m));
    }

    private SellableItemEntity CreateBundleSellable(string id) =>
        new() { SellableItemID = id, ReferenceID = id, Name = id, Type = SellableItemType.Bundle, IsActive = true };

    private SellableItemPriceEntity CreatePrice(
        string priceId,
        string itemId,
        decimal amount,
        CurrencyIsoCode currency = CurrencyIsoCode.EUR) =>
        new()
        {
            SellableItemPriceID = priceId,
            SellableItemID = itemId,
            Amount = new Money(amount, currency),
            IsActive = true
        };

    #region Failure — User Not Found

    [Test]
    [DisplayName("Should return failure with CO-004 when user is not found in repository")]
    public async Task ShouldReturnFailureWithCo004WhenUserNotFound()
    {
        // Given: the user repository returns failure
        UserRepositoryMock
            .Setup(x => x.GetByIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<UserEntity>(CommerceErrors.FailedToOperateWithOrderLines));

        CreateOrderCommand command = BuildValidCommand();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: result is failure with CO-004
        Assert.That(result.IsFailure, Is.True,
            "Expected failure when user is not found but got success");
        Assert.That(result.Error, Is.EqualTo(CommerceErrors.FailedToOperateWithOrderLines),
            $"Expected '{CommerceErrors.FailedToOperateWithOrderLines}' but got '{result.Error}'");

        UserRepositoryMock.Verify(
            x => x.GetByIdAsync(
                It.Is<string>(id => id == FakeUserId),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once,
            "Expected GetByIdAsync called once");

        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
        SellableItemPortMock.VerifyNoOtherCalls();
        SellableItemPricePortMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    #endregion

    #region Failure — GetOrderLine Fails

    [Test]
    [DisplayName("Should return failure with CO-004 when GetSellableItemByIdAsync fails for an order line")]
    public async Task ShouldReturnFailureWithCo004WhenGetSellableItemFails()
    {
        // Given: the item port returns failure
        SellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Domain.Catalog.Entities.SellableItemEntity>(CommerceErrors.FailedToOperateWithOrderLines));

        CreateOrderCommand command = BuildValidCommand();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: result is failure with CO-004
        Assert.That(result.IsFailure, Is.True,
            "Expected failure when item retrieval fails but got success");
        Assert.That(result.Error, Is.EqualTo(CommerceErrors.FailedToOperateWithOrderLines),
            $"Expected '{CommerceErrors.FailedToOperateWithOrderLines}' but got '{result.Error}'");

        PaymentsPortMock.VerifyNoOtherCalls();
        AtomicWriteStoreMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    #endregion

    #region Failure — Payment Process Fails

    [Test]
    [DisplayName("Should return failure with CO-007 when StartPaymentProcessAsync fails")]
    public async Task ShouldReturnFailureWithCo007WhenPaymentFails()
    {
        // Given: the payments port returns failure
        PaymentsPortMock
            .Setup(x => x.StartPaymentProcessAsync(It.IsAny<CheckoutOrderModel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PaymentAttemptEntity>(CommerceErrors.OrderPlacementFailed));

        CreateOrderCommand command = BuildValidCommand();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: result is failure with CO-007
        Assert.That(result.IsFailure, Is.True,
            "Expected failure when payment initiation fails but got success");
        Assert.That(result.Error, Is.EqualTo(CommerceErrors.OrderPlacementFailed),
            $"Expected '{CommerceErrors.OrderPlacementFailed}' but got '{result.Error}'");

        AtomicWriteStoreMock.Verify(
            x => x.CommitAsync(
                It.Is<TransactionalWriteBatch>(b => b.IdempotencyKey == FakeIdempotencyKey),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Never,
            "Expected CommitAsync never called when payment fails");

        AtomicWriteStoreMock.VerifyNoOtherCalls();
        OrderWritePortMock.VerifyNoOtherCalls();
        OrderLineWritePortMock.VerifyNoOtherCalls();
        PaymentAttemptWritePortMock.VerifyNoOtherCalls();
    }

    #endregion

    #region Failure — Commit Fails

    [Test]
    [DisplayName("Should return failure with E-999 when CommitAsync fails")]
    public async Task ShouldReturnFailureWithE999WhenCommitFails()
    {
        // Given: the atomic write store returns failure
        AtomicWriteStoreMock
            .Setup(x => x.CommitAsync(It.IsAny<TransactionalWriteBatch>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(DomainErrors.GenericError));

        CreateOrderCommand command = BuildValidCommand();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: result is failure with E-999
        Assert.That(result.IsFailure, Is.True,
            "Expected failure when CommitAsync fails but got success");
        Assert.That(result.Error, Is.EqualTo(DomainErrors.GenericError),
            $"Expected '{DomainErrors.GenericError}' but got '{result.Error}'");
    }

    #endregion

    #region LinkOrder Verification

    [Test]
    [DisplayName("Should call LinkOrder on the PaymentAttemptEntity before committing the batch")]
    public async Task ShouldCallLinkOrderOnPaymentAttemptEntityBeforeCommit()
    {
        // Given: the payments port returns a payment attempt entity
        PaymentAttemptEntity capturedAttempt = BuildValidPaymentAttemptEntity();

        PaymentsPortMock
            .Setup(x => x.StartPaymentProcessAsync(It.IsAny<CheckoutOrderModel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(capturedAttempt));

        CreateOrderCommand command = BuildValidCommand();

        // When: the handler processes the command
        Result<OrderCheckoutModel> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the payment attempt has OrderId set (LinkOrder was called before CommitAsync)
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure: '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(capturedAttempt.OrderId, Is.Not.Null.And.Not.Empty,
            "Expected OrderId to be set on the payment attempt after LinkOrder is called");
        Assert.That(capturedAttempt.UserId, Is.EqualTo(FakeUserId),
            $"Expected UserId '{FakeUserId}' on payment attempt after LinkOrder but got '{capturedAttempt.UserId}'");
    }

    #endregion
}

