using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Common.Interfaces.Subscription;

namespace VibraHeka.Application.FunctionalTests.Subscriptions.Commands.AdminUpdateUserSubscription;

/// <summary>
/// Sets up the subscription update handler and its collaborating ports for functional tests.
/// </summary>
public abstract class GenericAdminUpdateUserSubscriptionFunctionalTest
{
    protected const string UserId = "subscription-functional-user-123";
    protected Mock<ISubscriptionRepository> SubscriptionRepositoryMock = default!;
    protected Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    protected AdminUpdateUserSubscriptionCommandHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        SubscriptionRepositoryMock = new Mock<ISubscriptionRepository>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        CurrentUserServiceMock.Setup(service => service.UserId).Returns("subscription-functional-admin-456");

        Handler = new AdminUpdateUserSubscriptionCommandHandler(
            SubscriptionRepositoryMock.Object,
            CurrentUserServiceMock.Object,
            NullLogger<AdminUpdateUserSubscriptionCommandHandler>.Instance);
    }
}
