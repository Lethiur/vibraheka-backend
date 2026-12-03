using System.ComponentModel;
using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Services;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class SellableItemPriceServiceTest
{
    private Mock<ISellableItemPriceWritePort> _writePortMock = default!;
    private Mock<ISellableItemPricePort> _readPortMock = default!;
    private SellableItemPriceService _service = default!;

    [SetUp]
    public void SetUp()
    {
        _writePortMock = new Mock<ISellableItemPriceWritePort>();
        _readPortMock = new Mock<ISellableItemPricePort>();
        _service = new SellableItemPriceService(_writePortMock.Object, _readPortMock.Object);
    }

    [Test]
    [DisplayName("Should create deactivate operations for all active prices when excludePriceId is null")]
    public async Task ShouldDisableAllActivePricesWhenExcludePriceIdIsNull()
    {
        string itemId = Guid.NewGuid().ToString();
        SellableItemPriceEntity price1 = new() { SellableItemPriceID = Guid.NewGuid().ToString(), SellableItemID = itemId, IsActive = true };
        SellableItemPriceEntity price2 = new() { SellableItemPriceID = Guid.NewGuid().ToString(), SellableItemID = itemId, IsActive = true };

        Mock<ITransactionalWriteOperation> op1 = new();
        Mock<ITransactionalWriteOperation> op2 = new();

        _readPortMock
            .Setup(x => x.GetAllActivePricesBySellableItemIdAsync(itemId, CancellationToken.None))
            .ReturnsAsync(Result.Success<IEnumerable<SellableItemPriceEntity>>([price1, price2]));
        _writePortMock.Setup(x => x.DeactivatePrice(price1)).Returns(op1.Object);
        _writePortMock.Setup(x => x.DeactivatePrice(price2)).Returns(op2.Object);

        Result<IEnumerable<ITransactionalWriteOperation>> result =
            await _service.CreateTransactionToDisableAllPricesAsync(itemId, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        List<ITransactionalWriteOperation> ops = result.Value.ToList();
        Assert.That(ops, Has.Count.EqualTo(2));
        _writePortMock.Verify(x => x.DeactivatePrice(price1), Times.Once);
        _writePortMock.Verify(x => x.DeactivatePrice(price2), Times.Once);
    }

    [Test]
    [DisplayName("Should exclude target price from deactivate operations to avoid duplicate DynamoDB transaction item error")]
    public async Task ShouldExcludeTargetPriceFromDisableOperationsWhenAlreadyActive()
    {
        string itemId = Guid.NewGuid().ToString();
        string targetPriceId = Guid.NewGuid().ToString();
        string otherPriceId = Guid.NewGuid().ToString();

        SellableItemPriceEntity targetPrice = new() { SellableItemPriceID = targetPriceId, SellableItemID = itemId, IsActive = true };
        SellableItemPriceEntity otherPrice = new() { SellableItemPriceID = otherPriceId, SellableItemID = itemId, IsActive = true };

        Mock<ITransactionalWriteOperation> otherOp = new();

        _readPortMock
            .Setup(x => x.GetAllActivePricesBySellableItemIdAsync(itemId, CancellationToken.None))
            .ReturnsAsync(Result.Success<IEnumerable<SellableItemPriceEntity>>([targetPrice, otherPrice]));
        _writePortMock.Setup(x => x.DeactivatePrice(otherPrice)).Returns(otherOp.Object);

        Result<IEnumerable<ITransactionalWriteOperation>> result =
            await _service.CreateTransactionToDisableAllPricesAsync(itemId, CancellationToken.None, excludePriceId: targetPriceId);

        Assert.That(result.IsSuccess, Is.True);
        List<ITransactionalWriteOperation> ops = result.Value.ToList();
        Assert.That(ops, Has.Count.EqualTo(1));
        Assert.That(ops[0], Is.SameAs(otherOp.Object));

        _writePortMock.Verify(x => x.DeactivatePrice(otherPrice), Times.Once);
        _writePortMock.Verify(x => x.DeactivatePrice(targetPrice), Times.Never);
    }

    [Test]
    [DisplayName("Should deactivate all other active prices when multiple active prices coexist")]
    public async Task ShouldDeactivateAllOtherActivePricesWhenMultipleCoexist()
    {
        string itemId = Guid.NewGuid().ToString();
        string targetPriceId = Guid.NewGuid().ToString();
        string active15EurId = Guid.NewGuid().ToString();
        string active44EurId = Guid.NewGuid().ToString();

        SellableItemPriceEntity targetPrice = new() { SellableItemPriceID = targetPriceId, SellableItemID = itemId, IsActive = true };
        SellableItemPriceEntity active15Eur = new() { SellableItemPriceID = active15EurId, SellableItemID = itemId, IsActive = true };
        SellableItemPriceEntity active44Eur = new() { SellableItemPriceID = active44EurId, SellableItemID = itemId, IsActive = true };

        Mock<ITransactionalWriteOperation> op15 = new();
        Mock<ITransactionalWriteOperation> op44 = new();

        _readPortMock
            .Setup(x => x.GetAllActivePricesBySellableItemIdAsync(itemId, CancellationToken.None))
            .ReturnsAsync(Result.Success<IEnumerable<SellableItemPriceEntity>>([targetPrice, active15Eur, active44Eur]));
        _writePortMock.Setup(x => x.DeactivatePrice(active15Eur)).Returns(op15.Object);
        _writePortMock.Setup(x => x.DeactivatePrice(active44Eur)).Returns(op44.Object);

        Result<IEnumerable<ITransactionalWriteOperation>> result =
            await _service.CreateTransactionToDisableAllPricesAsync(itemId, CancellationToken.None, excludePriceId: targetPriceId);

        Assert.That(result.IsSuccess, Is.True);
        List<ITransactionalWriteOperation> ops = result.Value.ToList();
        Assert.That(ops, Has.Count.EqualTo(2));
        Assert.That(ops, Is.EquivalentTo(new[] { op15.Object, op44.Object }));

        _writePortMock.Verify(x => x.DeactivatePrice(active15Eur), Times.Once);
        _writePortMock.Verify(x => x.DeactivatePrice(active44Eur), Times.Once);
        _writePortMock.Verify(x => x.DeactivatePrice(targetPrice), Times.Never);
    }

    [Test]
    [DisplayName("Should return failure when fetching active prices fails")]
    public async Task ShouldReturnFailureWhenPortFails()
    {
        string itemId = Guid.NewGuid().ToString();
        _readPortMock
            .Setup(x => x.GetAllActivePricesBySellableItemIdAsync(itemId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<IEnumerable<SellableItemPriceEntity>>(DomainErrors.GenericError));

        Result<IEnumerable<ITransactionalWriteOperation>> result =
            await _service.CreateTransactionToDisableAllPricesAsync(itemId, CancellationToken.None, excludePriceId: Guid.NewGuid().ToString());

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(DomainErrors.GenericError));
        _writePortMock.VerifyNoOtherCalls();
    }
}
