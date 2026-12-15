using CSharpFunctionalExtensions;
using VibraHeka.Domain.Entities;
using DisplayName = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Infrastructure.IntegrationTests.Persistence.Repository.UserRepositoryTest;

/// <summary>
/// Confirms a bounded user page is read from the configured DynamoDB table.
/// </summary>
[TestFixture]
[Category("Integration")]
public sealed class GetPageAsyncTest : GenericUserRepositoryTest
{
    private readonly List<string> UserIdsToCleanup = [];

    [TearDown]
    public async Task CleanupPersistedUsers()
    {
        // Remove only the test records so the shared DynamoDB table remains unchanged for other suites.
        foreach (string userId in UserIdsToCleanup)
        {
            await CleanupUser(userId);
        }

        UserIdsToCleanup.Clear();
    }

    [Test]
    [DisplayName("Should return a bounded page and a continuation cursor for remaining users")]
    public async Task ShouldReturnBoundedPageFromDynamoDb()
    {
        // Given: two unique users are persisted so a one-item scan has a subsequent page.
        UserEntity firstUser = CreateValidUser();
        UserEntity secondUser = CreateValidUser();
        UserIdsToCleanup.Add(firstUser.Id);
        UserIdsToCleanup.Add(secondUser.Id);
        Result<string> firstSaveResult = await _userRepository.AddAsync(firstUser);
        Result<string> secondSaveResult = await _userRepository.AddAsync(secondUser);
        Assert.That(firstSaveResult.IsSuccess, Is.True,
            $"Expected user '{firstUser.Id}' to save but got '{(firstSaveResult.IsFailure ? firstSaveResult.Error : "N/A")}'");
        Assert.That(secondSaveResult.IsSuccess, Is.True,
            $"Expected user '{secondUser.Id}' to save but got '{(secondSaveResult.IsFailure ? secondSaveResult.Error : "N/A")}'");

        // When: the repository reads only one item from the DynamoDB user table.
        const int requestedLimit = 1;
        Result<UserPage> result = await _userRepository.GetPageAsync(
            requestedLimit,
            null,
            CancellationToken.None);

        // Then: DynamoDB returns no more than the requested count and keeps its continuation key.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected a successful page scan but got '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(result.Value.Items.Count, Is.LessThanOrEqualTo(requestedLimit),
            $"Expected no more than {requestedLimit} user but got {result.Value.Items.Count}");
        Assert.That(result.Value.ContinuationKey, Is.Not.Null.And.Not.Empty,
            "Expected a next-page cursor because at least two users are persisted.");
    }
}
