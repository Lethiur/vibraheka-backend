using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Commands.AdminActivatePrice;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminActivatePrice;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminActivatePriceCommandHandlerTest
{
    private Mock<IAtomicWriteStore> _writeStoreMock = default!;
    private Mock<ISellableItemPriceWritePort> _writePortMock = default!;
    private Mock<ISellableItemPricePort> _pricePortMock = default!;
    private Mock<ISellableItemPriceService> _priceServiceMock = default!;
    private Mock<ILogger<AdminActivatePriceCommandHandler>> _loggerMock = default!;
    private AdminActivatePriceCommandHandler _handler = default!;

    [SetUp]
    public void SetUp()
    {
        _writeStoreMock = new Mock<IAtomicWriteStore>();
        _writePortMock = new Mock<ISellableItemPriceWritePort>();
        _pricePortMock = new Mock<ISellableItemPricePort>();
        _priceServiceMock = new Mock<ISellableItemPriceService>();
        _loggerMock = new Mock<ILogger<AdminActivatePriceCommandHandler>>();

        _handler = new AdminActivatePriceCommandHandler(
            _writeStoreMock.Object,
            _writePortMock.Object,
            _pricePortMock.Object,
            _priceServiceMock.Object,
            _loggerMock.Object);
    }

    [Test]
    [DisplayName("Should exclude target price from disable operations and commit disable + activate atomically")]
    public async Task ShouldExcludeTargetPriceAndCommitTransaction()
    {
        string productId = Guid.NewGuid().ToString();
        string priceId = Guid.NewGuid().ToString();
        AdminActivatePriceCommand command = new(priceId, productId);

        Mock<ITransactionalWriteOperation> disableOtherOp = new();
        Mock<ITransactionalWriteOperation> activateTargetOp = new();
        TransactionalWriteBatch? capturedBatch = null;

        _pricePortMock
            .Setup(x => x.GetSellableItemPriceById(priceId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemPriceEntity
            {
                SellableItemPriceID = priceId,
                SellableItemID = productId
            }));
        _priceServiceMock
            .Setup(x => x.CreateTransactionToDisableAllPricesAsync(productId, CancellationToken.None, priceId))
            .ReturnsAsync(Result.Success<IEnumerable<ITransactionalWriteOperation>>([disableOtherOp.Object]));
        _writePortMock
            .Setup(x => x.ActivatePrice(priceId))
            .Returns(activateTargetOp.Object);
        _writeStoreMock
            .Setup(x => x.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => capturedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedBatch, Is.Not.Null);
        Assert.That(capturedBatch!.Operations, Has.Count.EqualTo(2));
        Assert.That(capturedBatch.Operations[0], Is.SameAs(disableOtherOp.Object));
        Assert.That(capturedBatch.Operations[1], Is.SameAs(activateTargetOp.Object));

        _pricePortMock.Verify(x => x.GetSellableItemPriceById(priceId, CancellationToken.None), Times.Once);
        _priceServiceMock.Verify(
            x => x.CreateTransactionToDisableAllPricesAsync(productId, CancellationToken.None, priceId),
            Times.Once);
        _writePortMock.Verify(x => x.ActivatePrice(priceId), Times.Once);
        _writeStoreMock.Verify(x => x.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should sanitize multiple previously active prices and commit all deactivations plus target activation")]
    public async Task ShouldSanitizeMultipleActivePricesAndCommitTransaction()
    {
        string productId = Guid.NewGuid().ToString();
        string targetPriceId = Guid.NewGuid().ToString();
        AdminActivatePriceCommand command = new(targetPriceId, productId);

        Mock<ITransactionalWriteOperation> disableFirstOp = new();
        Mock<ITransactionalWriteOperation> disableSecondOp = new();
        Mock<ITransactionalWriteOperation> activateTargetOp = new();
        TransactionalWriteBatch? capturedBatch = null;

        _pricePortMock
            .Setup(x => x.GetSellableItemPriceById(targetPriceId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemPriceEntity
            {
                SellableItemPriceID = targetPriceId,
                SellableItemID = productId
            }));
        _priceServiceMock
            .Setup(x => x.CreateTransactionToDisableAllPricesAsync(productId, CancellationToken.None, targetPriceId))
            .ReturnsAsync(Result.Success<IEnumerable<ITransactionalWriteOperation>>([
                disableFirstOp.Object,
                disableSecondOp.Object
            ]));
        _writePortMock
            .Setup(x => x.ActivatePrice(targetPriceId))
            .Returns(activateTargetOp.Object);
        _writeStoreMock
            .Setup(x => x.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => capturedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedBatch, Is.Not.Null);
        Assert.That(capturedBatch!.Operations, Has.Count.EqualTo(3));
        Assert.That(capturedBatch.Operations[0], Is.SameAs(disableFirstOp.Object));
        Assert.That(capturedBatch.Operations[1], Is.SameAs(disableSecondOp.Object));
        Assert.That(capturedBatch.Operations[2], Is.SameAs(activateTargetOp.Object));
    }

    [Test]
    [DisplayName("Should commit only activate operation when target price is already the sole active price")]
    public async Task ShouldCommitSingleOperationWhenTargetPriceIsAlreadyActive()
    {
        string productId = Guid.NewGuid().ToString();
        string priceId = Guid.NewGuid().ToString();
        AdminActivatePriceCommand command = new(priceId, productId);

        Mock<ITransactionalWriteOperation> activateTargetOp = new();
        TransactionalWriteBatch? capturedBatch = null;

        _pricePortMock
            .Setup(x => x.GetSellableItemPriceById(priceId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemPriceEntity
            {
                SellableItemPriceID = priceId,
                SellableItemID = productId
            }));
        _priceServiceMock
            .Setup(x => x.CreateTransactionToDisableAllPricesAsync(productId, CancellationToken.None, priceId))
            .ReturnsAsync(Result.Success<IEnumerable<ITransactionalWriteOperation>>([]));
        _writePortMock
            .Setup(x => x.ActivatePrice(priceId))
            .Returns(activateTargetOp.Object);
        _writeStoreMock
            .Setup(x => x.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None))
            .Callback<TransactionalWriteBatch, CancellationToken>((batch, _) => capturedBatch = batch)
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedBatch, Is.Not.Null);
        Assert.That(capturedBatch!.Operations, Has.Count.EqualTo(1));
        Assert.That(capturedBatch.Operations[0], Is.SameAs(activateTargetOp.Object));
    }

    [Test]
    [DisplayName("Should return failure and not commit when target price belongs to a different SellableItem")]
    public async Task ShouldReturnFailureWhenTargetPriceBelongsToDifferentSellableItem()
    {
        string requestedProductId = Guid.NewGuid().ToString();
        string otherProductId = Guid.NewGuid().ToString();
        string priceId = Guid.NewGuid().ToString();
        AdminActivatePriceCommand command = new(priceId, requestedProductId);

        _pricePortMock
            .Setup(x => x.GetSellableItemPriceById(priceId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemPriceEntity
            {
                SellableItemPriceID = priceId,
                SellableItemID = otherProductId
            }));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemPriceNotFound));
        _priceServiceMock.VerifyNoOtherCalls();
        _writePortMock.VerifyNoOtherCalls();
        _writeStoreMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return failure and not commit when target price is not found")]
    public async Task ShouldReturnFailureWhenTargetPriceIsNotFound()
    {
        string productId = Guid.NewGuid().ToString();
        string priceId = Guid.NewGuid().ToString();
        AdminActivatePriceCommand command = new(priceId, productId);

        _pricePortMock
            .Setup(x => x.GetSellableItemPriceById(priceId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<SellableItemPriceEntity>(CatalogErrors.SellableItemPriceNotFound));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemPriceNotFound));
        _priceServiceMock.VerifyNoOtherCalls();
        _writePortMock.VerifyNoOtherCalls();
        _writeStoreMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return failure and not commit transaction when disabling existing active prices fails")]
    public async Task ShouldReturnFailureAndNotCommitWhenDisableFails()
    {
        string productId = Guid.NewGuid().ToString();
        string priceId = Guid.NewGuid().ToString();
        AdminActivatePriceCommand command = new(priceId, productId);

        _pricePortMock
            .Setup(x => x.GetSellableItemPriceById(priceId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemPriceEntity
            {
                SellableItemPriceID = priceId,
                SellableItemID = productId
            }));
        _priceServiceMock
            .Setup(x => x.CreateTransactionToDisableAllPricesAsync(productId, CancellationToken.None, priceId))
            .ReturnsAsync(Result.Failure<IEnumerable<ITransactionalWriteOperation>>(DomainErrors.GenericError));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(DomainErrors.GenericError));
        _writePortMock.VerifyNoOtherCalls();
        _writeStoreMock.VerifyNoOtherCalls();
    }
}
