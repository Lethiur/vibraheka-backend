using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Application.Users.Queries.AdminGetUserSelectors;
using VibraHeka.Domain.Common.Interfaces.User;
using VibraHeka.Domain.Entities;

namespace VibraHeka.Application.UnitTests.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Provides the repository mock, token protector mock, and handler shared by selector-query tests.
/// </summary>
public abstract class GenericAdminGetUserSelectorsQueryHandlerTest
{
    protected Mock<IUserRepository> UserRepositoryMock = default!;
    protected Mock<IUserContinuationTokenProtector> TokenProtectorMock = default!;
    protected AdminGetUserSelectorsQueryHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        UserRepositoryMock = new Mock<IUserRepository>();
        TokenProtectorMock = new Mock<IUserContinuationTokenProtector>();
        Handler = new AdminGetUserSelectorsQueryHandler(
            UserRepositoryMock.Object,
            TokenProtectorMock.Object);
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
