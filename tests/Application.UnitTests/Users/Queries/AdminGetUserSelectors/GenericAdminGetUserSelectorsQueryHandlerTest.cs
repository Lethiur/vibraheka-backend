using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Application.Users.Queries.AdminGetUserSelectors;
using VibraHeka.Domain.Common.Interfaces.Subscription;
using VibraHeka.Domain.Common.Interfaces.User;
using VibraHeka.Domain.Entities;

namespace VibraHeka.Application.UnitTests.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Provides the repository mocks, logger mock, token protector mock, and handler shared by selector-query tests.
/// </summary>
public abstract class GenericAdminGetUserSelectorsQueryHandlerTest
{
    protected Mock<IUserRepository> UserRepositoryMock = default!;
    protected Mock<IUserContinuationTokenProtector> TokenProtectorMock = default!;
    protected Mock<ISubscriptionRepository> SubscriptionRepositoryMock = default!;
    protected Mock<ILogger<AdminGetUserSelectorsQueryHandler>> LoggerMock = default!;
    protected AdminGetUserSelectorsQueryHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        UserRepositoryMock = new Mock<IUserRepository>();
        TokenProtectorMock = new Mock<IUserContinuationTokenProtector>();
        SubscriptionRepositoryMock = new Mock<ISubscriptionRepository>();
        LoggerMock = new Mock<ILogger<AdminGetUserSelectorsQueryHandler>>();
        Handler = new AdminGetUserSelectorsQueryHandler(
            UserRepositoryMock.Object,
            TokenProtectorMock.Object,
            SubscriptionRepositoryMock.Object,
            LoggerMock.Object);
    }

    /// <summary>
    /// Configures the repository result shared by selector handler scenarios.
    /// </summary>
    protected void SetupPageResult(Result<UserPage> result)
    {
        UserRepositoryMock
            .Setup(repository => repository.GetPageAsync(
                It.IsAny<int>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
    }

    /// <summary>
    /// Configures the repository result for omnisearch scenarios.
    /// </summary>
    protected void SetupAllUsersResult(Result<IEnumerable<UserEntity>> result)
    {
        UserRepositoryMock
            .Setup(repository => repository.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
    }

    /// <summary>
    /// Configures the subscription lookup result for a specific user ID.
    /// </summary>
    protected void SetupSubscriptionResult(string userId, Result<SubscriptionEntity> result)
    {
        SubscriptionRepositoryMock
            .Setup(repository => repository.GetSubscriptionDetailsForUser(
                userId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
    }

    /// <summary>
    /// Configures the continuation-token protector for unprotect scenarios.
    /// </summary>
    protected void SetupUnprotectResult(bool isValid, string? continuationKey)
    {
        TokenProtectorMock
            .Setup(protector => protector.TryUnprotect(
                It.IsAny<string>(),
                out continuationKey))
            .Returns(isValid);
    }
}
