using Microsoft.Extensions.Logging;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminAddSubscriptionPlan;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminAddSubscriptionPlan;

public abstract class GenericAdminAddSubscriptionPlanTest
{
    protected Mock<ISubscriptionPlanWritePort> SubscriptionPlanWritePortMock = default!;
    protected Mock<ISellableItemRegistrationService> RegistrationServiceMock = default!;
    protected Mock<ITransactionalWriteOperation> SubscriptionPlanWriteOperationMock = default!;
    protected Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    protected Mock<ILogger<AdminAddSubscriptionPlanCommandHandler>> LoggerMock = default!;
    protected AdminAddSubscriptionPlanCommandHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        SubscriptionPlanWritePortMock = new Mock<ISubscriptionPlanWritePort>();
        RegistrationServiceMock = new Mock<ISellableItemRegistrationService>();
        SubscriptionPlanWriteOperationMock = new Mock<ITransactionalWriteOperation>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        LoggerMock = new Mock<ILogger<AdminAddSubscriptionPlanCommandHandler>>();
        SubscriptionPlanWritePortMock
            .Setup(port => port.CreateSubscriptionPlan(It.IsAny<SubscriptionPlanEntity>()))
            .Returns(SubscriptionPlanWriteOperationMock.Object);

        CurrentUserServiceMock
            .Setup(x => x.UserId)
            .Returns("admin-user-id");

        Handler = new AdminAddSubscriptionPlanCommandHandler(
            SubscriptionPlanWritePortMock.Object,
            RegistrationServiceMock.Object,
            CurrentUserServiceMock.Object,
            LoggerMock.Object);
    }

    protected static AdminAddSubscriptionPlanCommand BuildValidCommand() =>
        new(
            Name: "Plan Mensual Completo",
            Description: "Acceso ilimitado a todo el catalogo de grabaciones",
            Price: 29.99m,
            Interval: BillingInterval.Monthly,
            CurrencyCode: CurrencyIsoCode.EUR,
            IncludesFullCatalog: true);
}
