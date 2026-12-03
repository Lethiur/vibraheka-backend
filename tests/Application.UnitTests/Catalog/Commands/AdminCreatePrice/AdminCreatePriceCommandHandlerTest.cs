using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Commands.AdminCreatePrice;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminCreatePrice;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminCreatePriceCommandHandlerTest
{
    private Mock<ISellableItemPriceWritePort> _priceWritePortMock = default!;
    private Mock<ISellableItemPort> _sellableItemPortMock = default!;
    private Mock<IProductCreationWritePort> _productCreationWritePortMock = default!;
    private Mock<ICurrentUserService> _currentUserServiceMock = default!;
    private Mock<ISellableItemPriceService> _priceServiceMock = default!;
    private Mock<IAtomicWriteStore> _writeStoreMock = default!;
    private Mock<ILogger<AdminCreatePriceCommandHandler>> _loggerMock = default!;
    private AdminCreatePriceCommandHandler _handler = default!;

    [SetUp]
    public void SetUp()
    {
        _priceWritePortMock = new Mock<ISellableItemPriceWritePort>();
        _sellableItemPortMock = new Mock<ISellableItemPort>();
        _productCreationWritePortMock = new Mock<IProductCreationWritePort>();
        _currentUserServiceMock = new Mock<ICurrentUserService>();
        _priceServiceMock = new Mock<ISellableItemPriceService>();
        _writeStoreMock = new Mock<IAtomicWriteStore>();
        _loggerMock = new Mock<ILogger<AdminCreatePriceCommandHandler>>();

        _currentUserServiceMock.Setup(x => x.UserId).Returns("admin-user-1");

        _handler = new AdminCreatePriceCommandHandler(
            _priceWritePortMock.Object,
            _sellableItemPortMock.Object,
            _productCreationWritePortMock.Object,
            _currentUserServiceMock.Object,
            _priceServiceMock.Object,
            _writeStoreMock.Object,
            _loggerMock.Object);
    }

    [Test]
    [DisplayName("Should disable existing active prices and commit new active price atomically when SetToActive is true")]
    public async Task ShouldDisableExistingActivePricesAndCreateNewActivePriceAtomically()
    {
        string sellableItemId = Guid.NewGuid().ToString();
        AdminCreatePriceCommand command = new(sellableItemId, 44f, CurrencyIsoCode.EUR, SetToActive: true, BillingInterval.Monthly);

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(sellableItemId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = sellableItemId,
                ExternalProductID = "prod_123"
            }));

        Mock<ITransactionalWriteOperation> disableExistingOp = new();
        Mock<ITransactionalWriteOperation> createNewOp = new();
        SellableItemPriceEntity? createdEntity = null;
        TransactionalWriteBatch? capturedBatch = null;

        _priceServiceMock
            .Setup(x => x.CreateTransactionToDisableAllPricesAsync(sellableItemId, CancellationToken.None, null))
            .ReturnsAsync(Result.Success<IEnumerable<ITransactionalWriteOperation>>([disableExistingOp.Object]));

        _productCreationWritePortMock
            .Setup(x => x.AddSellableItemPriceToProduct(It.IsAny<SellableItemPriceEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(new ProductGatewayCreatedResponseModel
            {
                ProductGatewayID = "prod_123",
                ProductGatewayPriceID = "price_44_eur"
            }));

        _priceWritePortMock
            .Setup(x => x.CreateSellableItemPrice(It.IsAny<SellableItemPriceEntity>()))
            .Callback<SellableItemPriceEntity>(e => createdEntity = e)
            .Returns(createNewOp.Object);

        _writeStoreMock
            .Setup(x => x.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => capturedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<string> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(createdEntity, Is.Not.Null);
        Assert.That(createdEntity!.IsActive, Is.True);
        Assert.That(createdEntity.Amount.Amount, Is.EqualTo(44m));
        Assert.That(capturedBatch, Is.Not.Null);
        Assert.That(capturedBatch!.Operations, Has.Count.EqualTo(2));
        Assert.That(capturedBatch.Operations[0], Is.SameAs(disableExistingOp.Object));
        Assert.That(capturedBatch.Operations[1], Is.SameAs(createNewOp.Object));

        _priceServiceMock.Verify(
            x => x.CreateTransactionToDisableAllPricesAsync(sellableItemId, CancellationToken.None, null),
            Times.Once);
    }

    [Test]
    [DisplayName("Should fail and not create price in Stripe or DynamoDB when disabling existing active prices fails")]
    public async Task ShouldFailAndAbortWhenDisablingExistingActivePricesFails()
    {
        string sellableItemId = Guid.NewGuid().ToString();
        AdminCreatePriceCommand command = new(sellableItemId, 44f, CurrencyIsoCode.EUR, SetToActive: true, BillingInterval.Monthly);

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(sellableItemId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = sellableItemId,
                ExternalProductID = "prod_123"
            }));

        _priceServiceMock
            .Setup(x => x.CreateTransactionToDisableAllPricesAsync(sellableItemId, CancellationToken.None, null))
            .ReturnsAsync(Result.Failure<IEnumerable<ITransactionalWriteOperation>>(CatalogErrors.FailedToQuerySellableItemPrice));

        Result<string> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToQuerySellableItemPrice));

        _productCreationWritePortMock.VerifyNoOtherCalls();
        _priceWritePortMock.VerifyNoOtherCalls();
        _writeStoreMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should not disable existing active prices and create inactive price when SetToActive is false")]
    public async Task ShouldCreateInactivePriceWithoutDisablingExistingWhenSetToActiveIsFalse()
    {
        string sellableItemId = Guid.NewGuid().ToString();
        AdminCreatePriceCommand command = new(sellableItemId, 44f, CurrencyIsoCode.EUR, SetToActive: false, null);

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByIdAsync(sellableItemId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = sellableItemId,
                ExternalProductID = "prod_123"
            }));

        Mock<ITransactionalWriteOperation> createNewOp = new();
        SellableItemPriceEntity? createdEntity = null;
        TransactionalWriteBatch? capturedBatch = null;

        _productCreationWritePortMock
            .Setup(x => x.AddSellableItemPriceToProduct(It.IsAny<SellableItemPriceEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(new ProductGatewayCreatedResponseModel
            {
                ProductGatewayID = "prod_123",
                ProductGatewayPriceID = "price_44_eur"
            }));

        _priceWritePortMock
            .Setup(x => x.CreateSellableItemPrice(It.IsAny<SellableItemPriceEntity>()))
            .Callback<SellableItemPriceEntity>(e => createdEntity = e)
            .Returns(createNewOp.Object);

        _writeStoreMock
            .Setup(x => x.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => capturedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<string> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(createdEntity, Is.Not.Null);
        Assert.That(createdEntity!.IsActive, Is.False);
        Assert.That(capturedBatch, Is.Not.Null);
        Assert.That(capturedBatch!.Operations, Has.Count.EqualTo(1));
        Assert.That(capturedBatch.Operations[0], Is.SameAs(createNewOp.Object));

        _priceServiceMock.VerifyNoOtherCalls();
    }
}
