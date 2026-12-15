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
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminCreateBundle;

public abstract class GenericAdminCreateBundleTest
{
    protected Mock<IBundleComponentValidationService> BundleComponentValidationServiceMock = default!;
    protected Mock<IBundleWritePort> BundleWritePortMock = default!;
    protected Mock<IRegisterSellableProductUseCase> RegistrationServiceMock = default!;
    protected Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    protected Mock<ITransactionalWriteOperation> BundleWriteOperationMock = default!;
    protected AdminCreateBundleCommandHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        BundleComponentValidationServiceMock = new Mock<IBundleComponentValidationService>();
        BundleWritePortMock = new Mock<IBundleWritePort>();
        RegistrationServiceMock = new Mock<IRegisterSellableProductUseCase>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        BundleWriteOperationMock = new Mock<ITransactionalWriteOperation>();

        CurrentUserServiceMock.Setup(service => service.UserId).Returns("admin-user-001");
        BundleWritePortMock
            .Setup(port => port.CreateBundle(It.IsAny<BundleEntity>()))
            .Returns(BundleWriteOperationMock.Object);

        Handler = new AdminCreateBundleCommandHandler(
            BundleComponentValidationServiceMock.Object,
            BundleWritePortMock.Object,
            RegistrationServiceMock.Object,
            CurrentUserServiceMock.Object);
    }

    protected AdminCreateBundleCommand BuildValidCommand()
    {
        return new AdminCreateBundleCommand(
            "Starter bundle",
            "Starter bundle description",
            24.50m,
            CurrencyIsoCode.EUR,
            [
                new BundleComponentInput(
                    "recording-001", ProductType.DigitalRecording, 2),
                new BundleComponentInput(
                    "event-001", ProductType.Event, 1)
            ]);
    }

    protected void ConfigureSuccessfulPersistence()
    {
        BundleComponentValidationServiceMock
            .Setup(service => service.ValidateActiveComponentsAsync(
                It.IsAny<IReadOnlyCollection<BundleComponentInput>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        RegistrationServiceMock
            .Setup(service => service.RegisterAsync(
                It.IsAny<SellableItemRegistrationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));
    }
}
