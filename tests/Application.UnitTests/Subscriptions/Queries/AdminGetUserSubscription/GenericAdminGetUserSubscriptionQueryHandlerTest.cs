using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Subscriptions.Queries.AdminGetUserSubscription;
using VibraHeka.Domain.Common.Interfaces.Subscription;
using VibraHeka.Domain.Entities;

namespace VibraHeka.Application.UnitTests.Subscriptions.Queries.AdminGetUserSubscription;

/// <summary>
/// Provides the subscription repository mock and handler shared by admin query tests.
/// </summary>
public abstract class GenericAdminGetUserSubscriptionQueryHandlerTest
{
    protected Mock<ISubscriptionRepository> SubscriptionRepositoryMock = default!;
    protected AdminGetUserSubscriptionQueryHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        SubscriptionRepositoryMock = new Mock<ISubscriptionRepository>();
        Handler = new AdminGetUserSubscriptionQueryHandler(SubscriptionRepositoryMock.Object);
    }

    /// <summary>
    /// Configures the repository response for a subscription lookup scenario.
    /// </summary>
    protected void SetupSubscriptionResult(Result<SubscriptionEntity> result)
    {
        SubscriptionRepositoryMock
            .Setup(repository => repository.GetSubscriptionDetailsForUser(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
    }
}
