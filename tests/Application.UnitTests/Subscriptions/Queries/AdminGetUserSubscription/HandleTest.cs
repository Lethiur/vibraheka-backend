using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Subscriptions.Queries.AdminGetUserSubscription;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Subscriptions.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Subscriptions.Queries.AdminGetUserSubscription;

/// <summary>
/// Verifies that the admin subscription query delegates to the existing repository without external calls.
/// </summary>
[TestFixture]
[Category("Unit")]
public sealed class HandleTest : GenericAdminGetUserSubscriptionQueryHandlerTest
{
    [Test]
    [DisplayName("Should return the requested user's subscription")]
    public async Task ShouldReturnSubscriptionWhenRepositorySucceeds()
    {
        // Given: the repository has a subscription for the requested user.
        const string userId = "target-user";
        CancellationToken cancellationToken = CancellationToken.None;
        SubscriptionEntity expectedSubscription = new()
        {
            UserID = userId,
            EndDate = new DateTimeOffset(2031, 6, 12, 0, 0, 0, TimeSpan.Zero)
        };
        SetupSubscriptionResult(Result.Success(expectedSubscription));

        // When: the admin subscription query is handled.
        Result<SubscriptionEntity> result = await Handler.Handle(
            new AdminGetUserSubscriptionQuery(userId),
            cancellationToken);

        // Then: the exact subscription is returned from the repository.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected a successful lookup but got '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(result.Value, Is.SameAs(expectedSubscription),
            "Expected the handler to return the repository subscription instance unchanged.");
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser(
                It.Is<string>(requestedUserId => requestedUserId == userId),
                It.Is<CancellationToken>(token => token == cancellationToken)),
            Times.Once,
            $"Expected one subscription lookup for user '{userId}'.");
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should preserve no-subscription failure from the repository")]
    public async Task ShouldPropagateNoSubscriptionFailure()
    {
        // Given: the repository reports that the requested user has no subscription.
        const string userId = "user-without-subscription";
        const string expectedError = SubscriptionErrors.NoSubscriptionFound;
        CancellationToken cancellationToken = CancellationToken.None;
        SetupSubscriptionResult(Result.Failure<SubscriptionEntity>(expectedError));

        // When: the admin subscription query is handled.
        Result<SubscriptionEntity> result = await Handler.Handle(
            new AdminGetUserSubscriptionQuery(userId),
            cancellationToken);

        // Then: the missing-subscription domain error is passed through for HTTP mapping.
        Assert.That(result.IsFailure, Is.True,
            $"Expected a failed lookup but got success: {result.IsSuccess}");
        Assert.That(result.Error, Is.EqualTo(expectedError),
            $"Expected error '{expectedError}' but got '{result.Error}'");
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser(
                It.Is<string>(requestedUserId => requestedUserId == userId),
                It.Is<CancellationToken>(token => token == cancellationToken)),
            Times.Once,
            $"Expected one subscription lookup for user '{userId}'.");
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should preserve generic repository failure")]
    public async Task ShouldPropagateGenericRepositoryFailure()
    {
        // Given: the repository reports a non-missing subscription failure.
        const string userId = "target-user";
        const string expectedError = SubscriptionErrors.ErrorWhileSubscribing;
        CancellationToken cancellationToken = CancellationToken.None;
        SetupSubscriptionResult(Result.Failure<SubscriptionEntity>(expectedError));

        // When: the admin subscription query is handled.
        Result<SubscriptionEntity> result = await Handler.Handle(
            new AdminGetUserSubscriptionQuery(userId),
            cancellationToken);

        // Then: the generic repository error is not transformed by the query handler.
        Assert.That(result.IsFailure, Is.True,
            $"Expected a failed lookup but got success: {result.IsSuccess}");
        Assert.That(result.Error, Is.EqualTo(expectedError),
            $"Expected error '{expectedError}' but got '{result.Error}'");
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser(
                It.Is<string>(requestedUserId => requestedUserId == userId),
                It.Is<CancellationToken>(token => token == cancellationToken)),
            Times.Once,
            $"Expected one subscription lookup for user '{userId}'.");
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
    }
}
