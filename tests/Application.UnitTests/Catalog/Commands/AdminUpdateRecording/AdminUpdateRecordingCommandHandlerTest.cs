using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminUpdateRecording;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminUpdateRecording;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminUpdateRecordingCommandHandlerTest
{
    private Mock<IRecordingRegistryPort> _registryPortMock = default!;
    private Mock<ISellableItemPort> _sellableItemPortMock = default!;
    private Mock<IProductUpdateWritePort> _productUpdatePortMock = default!;
    private Mock<ICurrentUserService> _currentUserMock = default!;
    private AdminUpdateRecordingCommandHandler _handler = default!;

    [SetUp]
    public void SetUp()
    {
        _registryPortMock = new Mock<IRecordingRegistryPort>();
        _sellableItemPortMock = new Mock<ISellableItemPort>();
        _productUpdatePortMock = new Mock<IProductUpdateWritePort>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _currentUserMock.Setup(x => x.UserId).Returns("admin-user-1");

        _handler = new AdminUpdateRecordingCommandHandler(
            _registryPortMock.Object,
            _sellableItemPortMock.Object,
            _productUpdatePortMock.Object,
            _currentUserMock.Object,
            Mock.Of<ILogger<AdminUpdateRecordingCommandHandler>>());
    }

    [Test]
    [DisplayName("Should return NotFound when recording does not exist")]
    public async Task ShouldReturnNotFoundWhenRecordingDoesNotExist()
    {
        string id = Guid.NewGuid().ToString();
        _registryPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Failure<RecordingEntity>(RecordingErrors.NotFound));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateRecordingCommand(id, "New Name", "New Description", RecordingType.Taller, RecordingTier.Premium),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(RecordingErrors.NotFound));
        _productUpdatePortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should abort without updating DynamoDB when Stripe product update fails")]
    public async Task ShouldAbortWhenStripeUpdateFails()
    {
        string id = Guid.NewGuid().ToString();
        _registryPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new RecordingEntity { RecordingID = id, Name = "Old Name" }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-1",
                ReferenceID = id,
                ExternalProductID = "prod_123"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_123", "New Name", "New Description", CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>("S-004"));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateRecordingCommand(id, "New Name", "New Description", RecordingType.Taller, RecordingTier.Premium),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToUpdateProduct));
        _registryPortMock.Verify(x => x.UpdateRecordingAsync(It.IsAny<RecordingEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should sync Stripe, update recording, and update SellableItem name when Name changed")]
    public async Task ShouldUpdateStripeRecordingAndSellableItemNameWhenNameChanged()
    {
        string id = Guid.NewGuid().ToString();
        _registryPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new RecordingEntity { RecordingID = id, Name = "Old Name", Description = "Old Desc" }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-1",
                ReferenceID = id,
                ExternalProductID = "prod_123"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_123", "New Name", "New Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _registryPortMock
            .Setup(x => x.UpdateRecordingAsync(It.IsAny<RecordingEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _sellableItemPortMock
            .Setup(x => x.UpdateNameAsync("si-1", "New Name", "admin-user-1", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateRecordingCommand(id, "New Name", "New Description", RecordingType.Taller, RecordingTier.Premium),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _productUpdatePortMock.VerifyAll();
        _registryPortMock.Verify(x => x.UpdateRecordingAsync(
            It.Is<RecordingEntity>(r =>
                r.RecordingID == id &&
                r.Name == "New Name" &&
                r.Description == "New Description" &&
                r.RecordingType == RecordingType.Taller &&
                r.Tier == RecordingTier.Premium &&
                r.LastModifiedBy == "admin-user-1"),
            CancellationToken.None), Times.Once);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync("si-1", "New Name", "admin-user-1", CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should not update SellableItem name when Name has not changed")]
    public async Task ShouldSkipSellableItemNameUpdateWhenNameUnchanged()
    {
        string id = Guid.NewGuid().ToString();
        _registryPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new RecordingEntity { RecordingID = id, Name = "Same Name", Description = "Old Desc" }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-1",
                ReferenceID = id,
                ExternalProductID = "prod_123"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_123", "Same Name", "New Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _registryPortMock
            .Setup(x => x.UpdateRecordingAsync(It.IsAny<RecordingEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateRecordingCommand(id, "Same Name", "New Description", RecordingType.Meditacion, RecordingTier.Free),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should update recording without Stripe or SellableItem sync when SellableItem is not found")]
    public async Task ShouldUpdateRecordingWhenSellableItemNotFound()
    {
        string id = Guid.NewGuid().ToString();
        _registryPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new RecordingEntity { RecordingID = id, Name = "Old Name" }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Failure<SellableItemEntity>(CatalogErrors.SellableItemNotFound));

        _registryPortMock
            .Setup(x => x.UpdateRecordingAsync(It.IsAny<RecordingEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateRecordingCommand(id, "New Name", "New Description", RecordingType.Taller, RecordingTier.Premium),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _productUpdatePortMock.Verify(x => x.UpdateProductInGatewayAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _registryPortMock.Verify(x => x.UpdateRecordingAsync(It.IsAny<RecordingEntity>(), CancellationToken.None), Times.Once);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should abort without updating recording when SellableItem lookup fails unexpectedly")]
    public async Task ShouldAbortWhenSellableItemLookupFailsUnexpectedly()
    {
        string id = Guid.NewGuid().ToString();
        _registryPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new RecordingEntity { RecordingID = id, Name = "Old Name" }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Failure<SellableItemEntity>("DB-ERR"));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateRecordingCommand(id, "New Name", "New Description", RecordingType.Taller, RecordingTier.Premium),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo("DB-ERR"));
        _productUpdatePortMock.Verify(x => x.UpdateProductInGatewayAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _registryPortMock.Verify(x => x.UpdateRecordingAsync(It.IsAny<RecordingEntity>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should not update SellableItem name when DynamoDB recording update fails")]
    public async Task ShouldNotUpdateSellableItemNameWhenRecordingUpdateFails()
    {
        string id = Guid.NewGuid().ToString();
        _registryPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new RecordingEntity { RecordingID = id, Name = "Old Name" }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-1",
                ReferenceID = id,
                ExternalProductID = "prod_123"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_123", "New Name", "New Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _registryPortMock
            .Setup(x => x.UpdateRecordingAsync(It.IsAny<RecordingEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>(RecordingErrors.NotFound));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateRecordingCommand(id, "New Name", "New Description", RecordingType.Taller, RecordingTier.Premium),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(RecordingErrors.NotFound));
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should skip Stripe and SellableItemPort while updating recording when only Tier or Type changed")]
    public async Task ShouldSkipStripeAndSellableItemWhenOnlyTierOrTypeChanged()
    {
        string id = Guid.NewGuid().ToString();
        _registryPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new RecordingEntity
            {
                RecordingID = id,
                Name = "Same Name",
                Description = "Same Description",
                RecordingType = RecordingType.Masterclass,
                Tier = RecordingTier.Free
            }));

        _registryPortMock
            .Setup(x => x.UpdateRecordingAsync(It.IsAny<RecordingEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateRecordingCommand(id, "  Same Name  ", "  Same Description  ", RecordingType.Taller, RecordingTier.Premium),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _productUpdatePortMock.VerifyNoOtherCalls();
        _sellableItemPortMock.VerifyNoOtherCalls();
        _registryPortMock.Verify(x => x.UpdateRecordingAsync(
            It.Is<RecordingEntity>(r =>
                r.RecordingID == id &&
                r.Name == "Same Name" &&
                r.Description == "Same Description" &&
                r.RecordingType == RecordingType.Taller &&
                r.Tier == RecordingTier.Premium &&
                r.LastModifiedBy == "admin-user-1"),
            CancellationToken.None), Times.Once);
    }
}
