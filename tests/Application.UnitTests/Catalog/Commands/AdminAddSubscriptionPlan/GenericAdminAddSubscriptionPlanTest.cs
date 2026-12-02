using Microsoft.Extensions.Logging;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminAddSubscriptionPlan;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.In;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminAddSubscriptionPlan;

public abstract class GenericAdminAddSubscriptionPlanTest
{
    protected Mock<ISubscriptionPlanPort> SubscriptionPlanPortMock = default!;
    protected Mock<IRegisterSellableItemPort> RegisterSellableItemPortMock = default!;
    protected Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    protected Mock<ILogger<AdminAddSubscriptionPlanCommandHandler>> LoggerMock = default!;
    protected AdminAddSubscriptionPlanCommandHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        SubscriptionPlanPortMock = new Mock<ISubscriptionPlanPort>();
        RegisterSellableItemPortMock = new Mock<IRegisterSellableItemPort>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        LoggerMock = new Mock<ILogger<AdminAddSubscriptionPlanCommandHandler>>();

        CurrentUserServiceMock
            .Setup(x => x.UserId)
            .Returns("admin-user-id");

        Handler = new AdminAddSubscriptionPlanCommandHandler(
            SubscriptionPlanPortMock.Object,
            RegisterSellableItemPortMock.Object,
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
