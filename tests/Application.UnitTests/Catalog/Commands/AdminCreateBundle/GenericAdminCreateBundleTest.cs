using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Commands.AdminCreateBundle;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminCreateBundle;

public abstract class GenericAdminCreateBundleTest
{
    protected Mock<ISellableItemPort> SellableItemPortMock = default!;
    protected Mock<IBundleWritePort> BundleWritePortMock = default!;
    protected Mock<ISellableItemRegistrationService> RegistrationServiceMock = default!;
    protected Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    protected Mock<ITransactionalWriteOperation> BundleWriteOperationMock = default!;
    protected AdminCreateBundleCommandHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        SellableItemPortMock = new Mock<ISellableItemPort>();
        BundleWritePortMock = new Mock<IBundleWritePort>();
        RegistrationServiceMock = new Mock<ISellableItemRegistrationService>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        BundleWriteOperationMock = new Mock<ITransactionalWriteOperation>();

        CurrentUserServiceMock.Setup(service => service.UserId).Returns("admin-user-001");
        BundleWritePortMock
            .Setup(port => port.CreateBundle(It.IsAny<BundleEntity>()))
            .Returns(BundleWriteOperationMock.Object);

        Handler = new AdminCreateBundleCommandHandler(
            SellableItemPortMock.Object,
            BundleWritePortMock.Object,
            RegistrationServiceMock.Object,
            CurrentUserServiceMock.Object);
    }

    protected AdminCreateBundleCommand BuildValidCommand()
    {
        return new AdminCreateBundleCommand(
            "Starter bundle",
            24.50m,
            CurrencyIsoCode.EUR,
            [
                new CreateBundleComponentCommand(
                    "recording-001", ProductType.DigitalRecording, 2),
                new CreateBundleComponentCommand(
                    "event-001", ProductType.Event, 1)
            ]);
    }

    protected void ConfigureSuccessfulPersistence()
    {
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity
                {
                    SellableItemID = "sellable-recording-001",
                    ReferenceID = "recording-001",
                    ProductType = ProductType.DigitalRecording,
                    Name = "Recording 001",
                    IsActive = true
                },
                new SellableItemEntity
                {
                    SellableItemID = "sellable-event-001",
                    ReferenceID = "event-001",
                    ProductType = ProductType.Event,
                    Name = "Event 001",
                    IsActive = true
                }
            ]));

        RegistrationServiceMock
            .Setup(service => service.RegisterAsync(
                It.IsAny<SellableItemRegistrationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));
    }
}
