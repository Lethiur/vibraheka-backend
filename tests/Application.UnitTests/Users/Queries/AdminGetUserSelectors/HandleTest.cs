using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Users.Queries.AdminGetUserSelectors;
using VibraHeka.Domain.Common.Enums;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Subscriptions.Errors;
using VibraHeka.Domain.Users.Errors;
using AppUserErrors = VibraHeka.Application.Common.Exceptions.UserErrors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Verifies that the admin selector handler validates continuation tokens, delegates bounded page reads,
/// enriches users with subscription status, and preserves failures.
/// </summary>
[TestFixture]
[Category("Unit")]
public sealed class HandleTest : GenericAdminGetUserSelectorsQueryHandlerTest
{
    [Test]
    [DisplayName("Should return a page with users from every role and resolved subscription statuses when repositories succeed")]
    public async Task ShouldReturnUserPageWithResolvedSubscriptionStatusesWhenRepositoriesSucceed()
    {
        // Given: the repository returns one bounded page containing users with distinct roles and subscription states.
        CancellationToken cancellationToken = CancellationToken.None;
        const int expectedLimit = 25;
        const string expectedContinuationKey = "{\"Id\":\"next-user\"}";
        List<UserEntity> expectedUsers =
        [
            new() { Id = "user-id", Role = UserRole.User },
            new() { Id = "admin-id", Role = UserRole.Admin },
            new() { Id = "therapist-id", Role = UserRole.Therapist }
        ];
        UserPage expectedPage = new(expectedUsers, expectedContinuationKey);
        SetupPageResult(Result.Success(expectedPage));
        SetupSubscriptionResult(
            "user-id",
            Result.Success(new SubscriptionEntity { UserID = "user-id", SubscriptionStatus = SubscriptionStatus.Active }));
        SetupSubscriptionResult(
            "admin-id",
            Result.Success(new SubscriptionEntity { UserID = "admin-id", SubscriptionStatus = SubscriptionStatus.Trialing }));
        SetupSubscriptionResult(
            "therapist-id",
            Result.Failure<SubscriptionEntity>(SubscriptionErrors.NoSubscriptionFound));

        // When: the admin selector query asks the handler for a bounded page.
        AdminGetUserSelectorsQuery query = new(expectedLimit, null);
        Result<AdminUserPage> result = await Handler.Handle(query, cancellationToken);

        // Then: the handler preserves the complete page, resolves subscription statuses, and maps missing subscriptions to null.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected a successful lookup but got '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(result.Value.Items.Select(summary => summary.User.Id), Is.EqualTo(expectedUsers.Select(user => user.Id)),
            "Expected the handler to preserve every user returned in the page.");
        Assert.That(result.Value.Items.Select(summary => summary.User.Role),
            Is.EqualTo(new[] { UserRole.User, UserRole.Admin, UserRole.Therapist }),
            "Expected the page to include each supported user role.");
        Assert.That(result.Value.Items.Select(summary => summary.SubscriptionStatus),
            Is.EqualTo(new SubscriptionStatus?[] { SubscriptionStatus.Active, SubscriptionStatus.Trialing, null }),
            "Expected Active, Trialing, and null subscription statuses in page order.");
        Assert.That(result.Value.ContinuationKey, Is.EqualTo(expectedContinuationKey),
            $"Expected continuation key '{expectedContinuationKey}' but got '{result.Value.ContinuationKey}'");
        UserRepositoryMock.Verify(
            repository => repository.GetPageAsync(
                It.Is<int>(limit => limit == expectedLimit),
                It.Is<string?>(key => key == null),
                It.Is<CancellationToken>(token => token == cancellationToken)),
            Times.Once,
            "Expected exactly one page lookup with the supplied limit, cursor, and cancellation token.");
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser("user-id", cancellationToken),
            Times.Once);
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser("admin-id", cancellationToken),
            Times.Once);
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser("therapist-id", cancellationToken),
            Times.Once);
        LoggerMock.VerifyNoOtherCalls();
        UserRepositoryMock.VerifyNoOtherCalls();
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        TokenProtectorMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return null subscription status and log a warning when a subscription lookup fails with a transient error")]
    public async Task ShouldDegradeGracefullyWhenSubscriptionLookupFailsWithNonMissingError()
    {
        // Given: a page of two users where one subscription lookup fails transiently and the other succeeds.
        CancellationToken cancellationToken = CancellationToken.None;
        UserPage page = new(
            [
                new() { Id = "failing-user", Role = UserRole.User },
                new() { Id = "active-user", Role = UserRole.User }
            ],
            null);
        SetupPageResult(Result.Success(page));
        SetupSubscriptionResult(
            "failing-user",
            Result.Failure<SubscriptionEntity>(AppUserErrors.UnexpectedError));
        SetupSubscriptionResult(
            "active-user",
            Result.Success(new SubscriptionEntity { UserID = "active-user", SubscriptionStatus = SubscriptionStatus.Active }));

        // When: the admin selector query is handled.
        Result<AdminUserPage> result = await Handler.Handle(new AdminGetUserSelectorsQuery(20, null), cancellationToken);

        // Then: the whole page succeeds with null for the failed lookup and logs a warning.
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.Items.Count, Is.EqualTo(2));
        Assert.That(result.Value.Items[0].User.Id, Is.EqualTo("failing-user"));
        Assert.That(result.Value.Items[0].SubscriptionStatus, Is.Null);
        Assert.That(result.Value.Items[1].User.Id, Is.EqualTo("active-user"));
        Assert.That(result.Value.Items[1].SubscriptionStatus, Is.EqualTo(SubscriptionStatus.Active));
        LoggerMock.Verify(
            logger => logger.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) =>
                    state.ToString()!.Contains("failing-user") &&
                    state.ToString()!.Contains(AppUserErrors.UnexpectedError)),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser("failing-user", cancellationToken),
            Times.Once);
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser("active-user", cancellationToken),
            Times.Once);
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should unprotect a valid continuation token and pass the cursor key to the repository")]
    public async Task ShouldUnprotectContinuationTokenAndForwardCursor()
    {
        // Given: a valid protected cursor that unprotects to a repository continuation key.
        CancellationToken cancellationToken = CancellationToken.None;
        const int requestedLimit = 10;
        const string protectedToken = "protected-token";
        const string unprotectedKey = "{\"Id\":\"cursor-user\"}";
        UserPage expectedPage = new([new() { Id = "next-user", Role = UserRole.User }], null);
        SetupUnprotectResult(true, unprotectedKey);
        SetupPageResult(Result.Success(expectedPage));
        SetupSubscriptionResult(
            "next-user",
            Result.Failure<SubscriptionEntity>(SubscriptionErrors.NoSubscriptionFound));

        // When: the admin selector query is handled with the protected cursor.
        Result<AdminUserPage> result = await Handler.Handle(
            new AdminGetUserSelectorsQuery(requestedLimit, protectedToken),
            cancellationToken);

        // Then: the unprotected cursor is forwarded to the repository.
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.Items[0].SubscriptionStatus, Is.Null);
        string? ignored;
        TokenProtectorMock.Verify(
            protector => protector.TryUnprotect(protectedToken, out ignored),
            Times.Once);
        UserRepositoryMock.Verify(
            repository => repository.GetPageAsync(requestedLimit, unprotectedKey, cancellationToken),
            Times.Once);
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser("next-user", cancellationToken),
            Times.Once);
        UserRepositoryMock.VerifyNoOtherCalls();
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        TokenProtectorMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should fail with invalid continuation token without calling repository when unprotect fails")]
    public async Task ShouldFailWhenContinuationTokenIsInvalid()
    {
        // Given: a tampered or expired continuation token.
        CancellationToken cancellationToken = CancellationToken.None;
        const string tamperedToken = "tampered-token";
        SetupUnprotectResult(false, null);

        // When: the admin selector query is handled.
        Result<AdminUserPage> result = await Handler.Handle(
            new AdminGetUserSelectorsQuery(50, tamperedToken),
            cancellationToken);

        // Then: the handler returns US-020 without touching either repository.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(UserErrors.InvalidContinuationToken));
        string? ignored;
        TokenProtectorMock.Verify(
            protector => protector.TryUnprotect(tamperedToken, out ignored),
            Times.Once);
        UserRepositoryMock.VerifyNoOtherCalls();
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        TokenProtectorMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should preserve repository failure when retrieving a user page")]
    public async Task ShouldPropagateRepositoryFailure()
    {
        // Given: the repository reports a page lookup failure.
        const string expectedError = AppUserErrors.UnexpectedError;
        const int requestedLimit = 50;
        const string protectedToken = "valid-protected-token";
        const string continuationKey = "{\"Id\":\"cursor-user\"}";
        CancellationToken cancellationToken = CancellationToken.None;
        SetupUnprotectResult(true, continuationKey);
        SetupPageResult(Result.Failure<UserPage>(expectedError));

        // When: the admin selector query is handled.
        Result<AdminUserPage> result = await Handler.Handle(
            new AdminGetUserSelectorsQuery(requestedLimit, protectedToken),
            cancellationToken);

        // Then: the exact repository error is passed back to the caller without looking up subscriptions.
        Assert.That(result.IsFailure, Is.True,
            $"Expected a failed lookup but got success: {result.IsSuccess}");
        Assert.That(result.Error, Is.EqualTo(expectedError),
            $"Expected repository error '{expectedError}' but got '{result.Error}'");
        string? ignored;
        TokenProtectorMock.Verify(
            protector => protector.TryUnprotect(protectedToken, out ignored),
            Times.Once);
        UserRepositoryMock.Verify(
            repository => repository.GetPageAsync(
                It.Is<int>(limit => limit == requestedLimit),
                It.Is<string?>(key => key == continuationKey),
                It.Is<CancellationToken>(token => token == cancellationToken)),
            Times.Once,
            "Expected exactly one page lookup with the supplied limit, cursor, and cancellation token.");
        UserRepositoryMock.VerifyNoOtherCalls();
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        TokenProtectorMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should filter users case-insensitively across name and email fields with multi-token omnisearch")]
    public async Task ShouldFilterUsersWithCaseInsensitiveMultiTokenOmnisearch()
    {
        // Given: a repository containing users matching different combinations of FirstName, MiddleName, LastName, and Email.
        CancellationToken cancellationToken = CancellationToken.None;
        UserEntity multiTokenMatch = new()
        {
            Id = "match-multi",
            FirstName = "Ana",
            MiddleName = "Maria",
            LastName = "Garcia",
            Email = "ana@example.com",
            Role = UserRole.User
        };
        UserEntity middleNameMatch = new()
        {
            Id = "match-middle",
            FirstName = "Luis",
            MiddleName = "Ana",
            LastName = "Garcia-Lopez",
            Email = "luis@example.com",
            Role = UserRole.Therapist
        };
        UserEntity emailAndLastNameMatch = new()
        {
            Id = "match-email-last",
            FirstName = "Carlos",
            MiddleName = "",
            LastName = "Garcia",
            Email = "ana.carlos@example.com",
            Role = UserRole.Admin
        };
        UserEntity partialOnlyMatch = new()
        {
            Id = "no-match-partial",
            FirstName = "Ana",
            MiddleName = "",
            LastName = "Perez",
            Email = "ana.perez@example.com",
            Role = UserRole.User
        };

        SetupAllUsersResult(Result.Success<IEnumerable<UserEntity>>(
            [multiTokenMatch, middleNameMatch, emailAndLastNameMatch, partialOnlyMatch]));
        SetupSubscriptionResult(
            "match-multi",
            Result.Success(new SubscriptionEntity { UserID = "match-multi", SubscriptionStatus = SubscriptionStatus.Active }));
        SetupSubscriptionResult(
            "match-middle",
            Result.Failure<SubscriptionEntity>(SubscriptionErrors.NoSubscriptionFound));

        // When: searching with multi-token uppercase/mixed-case term and limit of 2.
        Result<AdminUserPage> result = await Handler.Handle(
            new AdminGetUserSelectorsQuery(2, null, Search: "  ANA   garcia "),
            cancellationToken);

        // Then: only users matching every token across name/email fields are returned up to Limit, with null ContinuationKey.
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.ContinuationKey, Is.Null);
        Assert.That(result.Value.Items.Select(summary => summary.User.Id),
            Is.EqualTo(new[] { "match-multi", "match-middle" }));
        Assert.That(result.Value.Items.Select(summary => summary.SubscriptionStatus),
            Is.EqualTo(new SubscriptionStatus?[] { SubscriptionStatus.Active, null }));
        UserRepositoryMock.Verify(repository => repository.GetAllAsync(cancellationToken), Times.Once);
        UserRepositoryMock.Verify(
            repository => repository.GetPageAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            Times.Never);
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser("match-multi", cancellationToken),
            Times.Once);
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser("match-middle", cancellationToken),
            Times.Once);
        UserRepositoryMock.VerifyNoOtherCalls();
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        TokenProtectorMock.VerifyNoOtherCalls();
    }

    [TestCase("")]
    [TestCase("   ")]
    [DisplayName("Should fall back to paginated GetPageAsync when search is blank or whitespace")]
    public async Task ShouldFallBackToPaginatedGetPageAsyncWhenSearchIsBlank(string blankSearch)
    {
        // Given: a blank or whitespace search term and a paginated repository response.
        CancellationToken cancellationToken = CancellationToken.None;
        UserPage expectedPage = new([new() { Id = "paged-user", Role = UserRole.User }], "{\"Id\":\"cursor\"}");
        SetupPageResult(Result.Success(expectedPage));
        SetupSubscriptionResult(
            "paged-user",
            Result.Failure<SubscriptionEntity>(SubscriptionErrors.NoSubscriptionFound));

        // When: handling the query with blank search.
        Result<AdminUserPage> result = await Handler.Handle(
            new AdminGetUserSelectorsQuery(15, null, Search: blankSearch),
            cancellationToken);

        // Then: GetPageAsync is called and GetAllAsync is never called.
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.Items.Select(summary => summary.User.Id), Is.EqualTo(new[] { "paged-user" }));
        Assert.That(result.Value.ContinuationKey, Is.EqualTo("{\"Id\":\"cursor\"}"));
        UserRepositoryMock.Verify(repository => repository.GetPageAsync(15, null, cancellationToken), Times.Once);
        UserRepositoryMock.Verify(repository => repository.GetAllAsync(It.IsAny<CancellationToken>()), Times.Never);
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser("paged-user", cancellationToken),
            Times.Once);
        UserRepositoryMock.VerifyNoOtherCalls();
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        TokenProtectorMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should propagate repository failure during omnisearch")]
    public async Task ShouldPropagateRepositoryFailureDuringOmnisearch()
    {
        // Given: GetAllAsync fails.
        CancellationToken cancellationToken = CancellationToken.None;
        SetupAllUsersResult(Result.Failure<IEnumerable<UserEntity>>(AppUserErrors.UnexpectedError));

        // When: handling an omnisearch query.
        Result<AdminUserPage> result = await Handler.Handle(
            new AdminGetUserSelectorsQuery(25, null, Search: "ana"),
            cancellationToken);

        // Then: the failure is propagated without querying subscriptions.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(AppUserErrors.UnexpectedError));
        UserRepositoryMock.Verify(repository => repository.GetAllAsync(cancellationToken), Times.Once);
        UserRepositoryMock.VerifyNoOtherCalls();
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        TokenProtectorMock.VerifyNoOtherCalls();
    }
}
