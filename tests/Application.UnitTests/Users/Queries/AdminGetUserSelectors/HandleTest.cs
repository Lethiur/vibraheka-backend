using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Users.Queries.AdminGetUserSelectors;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Users.Errors;
using AppUserErrors = VibraHeka.Application.Common.Exceptions.UserErrors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Verifies that the admin selector handler validates continuation tokens, delegates bounded page reads, and preserves failures.
/// </summary>
[TestFixture]
[Category("Unit")]
public sealed class HandleTest : GenericAdminGetUserSelectorsQueryHandlerTest
{
    [Test]
    [DisplayName("Should return a page with users from every role when the repository succeeds")]
    public async Task ShouldReturnUserPageWhenRepositorySucceeds()
    {
        // Given: the repository returns one bounded page containing users with distinct roles.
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

        // When: the admin selector query asks the repository for a bounded page.
        AdminGetUserSelectorsQuery query = new(expectedLimit, null);
        Result<UserPage> result = await Handler.Handle(query, cancellationToken);

        // Then: the handler preserves the complete page and forwards its request values.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected a successful lookup but got '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(result.Value.Items.Select(user => user.Id), Is.EqualTo(expectedUsers.Select(user => user.Id)),
            "Expected the handler to preserve every user returned in the page.");
        Assert.That(result.Value.Items.Select(user => user.Role),
            Is.EqualTo(new[] { UserRole.User, UserRole.Admin, UserRole.Therapist }),
            "Expected the page to include each supported user role.");
        Assert.That(result.Value.ContinuationKey, Is.EqualTo(expectedContinuationKey),
            $"Expected continuation key '{expectedContinuationKey}' but got '{result.Value.ContinuationKey}'");
        UserRepositoryMock.Verify(
            repository => repository.GetPageAsync(
                It.Is<int>(limit => limit == expectedLimit),
                It.Is<string?>(key => key == null),
                It.Is<CancellationToken>(token => token == cancellationToken)),
            Times.Once,
            "Expected exactly one page lookup with the supplied limit, cursor, and cancellation token.");
        UserRepositoryMock.VerifyNoOtherCalls();
        TokenProtectorMock.VerifyNoOtherCalls();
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

        // When: the admin selector query is handled with the protected cursor.
        Result<UserPage> result = await Handler.Handle(
            new AdminGetUserSelectorsQuery(requestedLimit, protectedToken),
            cancellationToken);

        // Then: the unprotected cursor is forwarded to the repository.
        Assert.That(result.IsSuccess, Is.True);
        string? ignored;
        TokenProtectorMock.Verify(
            protector => protector.TryUnprotect(protectedToken, out ignored),
            Times.Once);
        UserRepositoryMock.Verify(
            repository => repository.GetPageAsync(requestedLimit, unprotectedKey, cancellationToken),
            Times.Once);
        UserRepositoryMock.VerifyNoOtherCalls();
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
        Result<UserPage> result = await Handler.Handle(
            new AdminGetUserSelectorsQuery(50, tamperedToken),
            cancellationToken);

        // Then: the handler returns US-020 without touching the repository.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(UserErrors.InvalidContinuationToken));
        string? ignored;
        TokenProtectorMock.Verify(
            protector => protector.TryUnprotect(tamperedToken, out ignored),
            Times.Once);
        UserRepositoryMock.VerifyNoOtherCalls();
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
        Result<UserPage> result = await Handler.Handle(
            new AdminGetUserSelectorsQuery(requestedLimit, protectedToken),
            cancellationToken);

        // Then: the exact repository error is passed back to the caller.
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
        TokenProtectorMock.VerifyNoOtherCalls();
    }
}
