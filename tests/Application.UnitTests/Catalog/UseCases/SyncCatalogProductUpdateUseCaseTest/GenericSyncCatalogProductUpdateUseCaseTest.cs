using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.UnitTests.Catalog.UseCases.SyncCatalogProductUpdateUseCaseTest;

public abstract class GenericSyncCatalogProductUpdateUseCaseTest
{
    protected Mock<ISellableItemPort> SellableItemPortMock = default!;
    protected Mock<ISellableItemWritePort> SellableItemWritePortMock = default!;
    protected Mock<IProductUpdateWritePort> ProductUpdateWritePortMock = default!;
    protected Mock<IAtomicWriteStore> TransactionStoreMock = default!;
    protected Mock<ITransactionalWriteOperation> ProductWriteOperationMock = default!;
    protected Mock<ITransactionalWriteOperation> SellableWriteOperationMock = default!;
    protected SellableItemEntity SellableItem = default!;
    protected CatalogProductUpdateRequest Request = default!;
    protected SyncCatalogProductUpdateUseCase UseCase = default!;

    [SetUp]
    public virtual void SetUp()
    {
        SellableItemPortMock = new Mock<ISellableItemPort>();
        SellableItemWritePortMock = new Mock<ISellableItemWritePort>();
        ProductUpdateWritePortMock = new Mock<IProductUpdateWritePort>();
        TransactionStoreMock = new Mock<IAtomicWriteStore>();
        ProductWriteOperationMock = new Mock<ITransactionalWriteOperation>();
        SellableWriteOperationMock = new Mock<ITransactionalWriteOperation>();
        SellableItem = new SellableItemEntity
        {
            SellableItemID = "sellable-item-001",
            ProductType = ProductType.DigitalRecording,
            ReferenceID = "recording-001",
            Name = "Old name",
            ExternalProductID = "gateway-product-001"
        };
        Request = new CatalogProductUpdateRequest
        {
            ProductReference = new ProductReference(ProductType.DigitalRecording, "recording-001"),
            CurrentProduct = new ProductEntity
            {
                ID = "recording-001",
                Name = "Old name",
                Description = "Old description"
            },
            UpdatedProduct = new ProductEntity
            {
                ID = "recording-001",
                Name = "New name",
                Description = "New description",
                LastModifiedBy = "admin-user-001"
            },
            ProductWriteOperation = ProductWriteOperationMock.Object,
            PersistenceFailureError = "RECORDING-PERSISTENCE-FAILED"
        };
        SellableItemPortMock
            .Setup(port => port.GetSellableItemByProductReferenceAsync(
                Request.ProductReference, CancellationToken.None))
            .ReturnsAsync(Result.Success(SellableItem));
        SellableItemWritePortMock
            .Setup(port => port.UpdateSellableItem(It.IsAny<SellableItemEntity>()))
            .Returns(SellableWriteOperationMock.Object);
        ProductUpdateWritePortMock
            .Setup(port => port.UpdateProductInGatewayAsync(
                "gateway-product-001", "New name", "New description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));
        TransactionStoreMock
            .Setup(store => store.CommitAsync(It.IsAny<TransactionalWriteBatch>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        SynchronousStripeProductUpdateDispatcher productUpdateDispatcher = new(
            ProductUpdateWritePortMock.Object,
            TransactionStoreMock.Object,
            Mock.Of<ILogger<SynchronousStripeProductUpdateDispatcher>>());

        UseCase = new SyncCatalogProductUpdateUseCase(
            SellableItemPortMock.Object,
            SellableItemWritePortMock.Object,
            productUpdateDispatcher,
            new Mock<ILogger<SyncCatalogProductUpdateUseCase>>().Object);
    }
}
