using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.UnitTests.Catalog.Services.SellableItemRegistrationServiceTest;

public abstract class GenericSellableItemRegistrationServiceTest
{
    protected Mock<IProductCreationWritePort> ProductCreationWritePortMock = default!;
    protected Mock<ISellableItemPriceWritePort> SellableItemPriceWritePortMock = default!;
    protected Mock<ISellableItemWritePort> SellableItemWritePortMock = default!;
    protected Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    protected Mock<IAtomicWriteStore> TransactionStoreMock = default!;
    protected Mock<ITransactionalWriteOperation> TransactionOperationMock = default!;
    protected Mock<ITransactionalWriteOperation> SellableItemPriceOperationMock = default!;
    protected SellableItemRegistrationService Service = default!;

    [SetUp]
    public virtual void SetUp()
    {
        ProductCreationWritePortMock = new Mock<IProductCreationWritePort>();
        SellableItemPriceWritePortMock = new Mock<ISellableItemPriceWritePort>();
        SellableItemWritePortMock = new Mock<ISellableItemWritePort>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        TransactionStoreMock = new Mock<IAtomicWriteStore>();
        TransactionOperationMock = new Mock<ITransactionalWriteOperation>();
        SellableItemPriceOperationMock = new Mock<ITransactionalWriteOperation>();

        CurrentUserServiceMock
            .Setup(service => service.UserId)
            .Returns("user-registration-test");
        ProductCreationWritePortMock
            .Setup(port => port.CreateProductInGatewayAsync(
                It.IsAny<ProductEntity>(),
                It.IsAny<SellableItemPriceEntity>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ProductGatewayCreatedResponseModel
            {
                ProductGatewayID = "gateway-product-001",
                ProductGatewayPriceID = "gateway-price-001"
            }));
        SellableItemWritePortMock
            .Setup(port => port.CreateSellableItem(It.IsAny<SellableItemEntity>()))
            .Returns(TransactionOperationMock.Object);
        SellableItemPriceWritePortMock
            .Setup(port => port.CreateSellableItemPrice(It.IsAny<SellableItemPriceEntity>()))
            .Returns(SellableItemPriceOperationMock.Object);
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        Service = new SellableItemRegistrationService(
            ProductCreationWritePortMock.Object,
            SellableItemPriceWritePortMock.Object,
            SellableItemWritePortMock.Object,
            CurrentUserServiceMock.Object,
            TransactionStoreMock.Object,
            new Mock<ILogger<SellableItemRegistrationService>>().Object);
    }
}
