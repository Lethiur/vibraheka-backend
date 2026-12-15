using CSharpFunctionalExtensions;
using VibraHeka.Domain.Entities;
using DisplayName = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Infrastructure.IntegrationTests.Persistence.Repository.UserRepositoryTest;

/// <summary>
/// Confirms the all-user repository lookup reads persisted records across role values.
/// </summary>
[TestFixture]
[Category("Integration")]
public sealed class GetAllAsyncTest : GenericUserRepositoryTest
{
    private readonly List<string> UserIdsToCleanup = [];

    [TearDown]
    public async Task CleanupPersistedUsers()
    {
        // Delete only records created by this test so the shared test table stays clean.
        foreach (string userId in UserIdsToCleanup)
        {
            await CleanupUser(userId);
        }

        UserIdsToCleanup.Clear();
    }

    [Test]
    [DisplayName("Should return persisted users across every role")]
    public async Task ShouldReturnPersistedUsersWithEveryRole()
    {
        // Given: one persisted user for each role supported by the administrative selector.
        UserEntity user = CreateValidUser();
        user.Role = UserRole.User;
        UserEntity admin = CreateValidUser();
        admin.Role = UserRole.Admin;
        UserEntity therapist = CreateValidUser();
        therapist.Role = UserRole.Therapist;
        List<UserEntity> expectedUsers = [user, admin, therapist];

        foreach (UserEntity expectedUser in expectedUsers)
        {
            UserIdsToCleanup.Add(expectedUser.Id);
            Result<string> saveResult = await _userRepository.AddAsync(expectedUser);
            Assert.That(saveResult.IsSuccess, Is.True,
                $"Expected user '{expectedUser.Id}' to save but got '{(saveResult.IsFailure ? saveResult.Error : "N/A")}'");
        }

        // When: the repository scans for all users.
        Result<IEnumerable<UserEntity>> result = await _userRepository.GetAllAsync(CancellationToken.None);

        // Then: every inserted user is returned with its original role and selector fields.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected the all-user scan to succeed but got '{(result.IsFailure ? result.Error : "N/A")}'");
        foreach (UserEntity expectedUser in expectedUsers)
        {
            UserEntity? actualUser = result.Value.SingleOrDefault(user => user.Id == expectedUser.Id);
            Assert.That(actualUser, Is.Not.Null,
                $"Expected the full scan to contain user '{expectedUser.Id}'.");
            Assert.That(actualUser!.Email, Is.EqualTo(expectedUser.Email),
                $"Expected email '{expectedUser.Email}' but got '{actualUser.Email}'");
            Assert.That(actualUser.FirstName, Is.EqualTo(expectedUser.FirstName),
                $"Expected first name '{expectedUser.FirstName}' but got '{actualUser.FirstName}'");
            Assert.That(actualUser.LastName, Is.EqualTo(expectedUser.LastName),
                $"Expected last name '{expectedUser.LastName}' but got '{actualUser.LastName}'");
            Assert.That(actualUser.Role, Is.EqualTo(expectedUser.Role),
                $"Expected role '{expectedUser.Role}' but got '{actualUser.Role}'");
        }
    }
}
