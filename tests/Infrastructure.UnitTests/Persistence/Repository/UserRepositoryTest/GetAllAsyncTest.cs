using System.Collections.Generic;
using System.Linq;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using CSharpFunctionalExtensions;
using Moq;
using VibraHeka.Domain.Entities;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Models;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Infrastructure.UnitTests.Persistence.Repository.UserRepositoryTest;

/// <summary>
/// Preserves basic role-mapping coverage for the repository's unbounded scan method.
/// </summary>
[TestFixture]
[Category("Unit")]
public sealed class GetAllAsyncTest : GenericUserRepositoryTest
{
    [Test]
    [DisplayName("Should map every user role from an unbounded scan")]
    public async Task ShouldReturnAllUsersFromScan()
    {
        // Given: the DynamoDB scan returns users with distinct roles.
        CancellationToken cancellationToken = CancellationToken.None;
        List<UserDBModel> models =
        [
            new() { Id = "user-id", Email = "user@example.com", Role = UserRole.User },
            new() { Id = "admin-id", Email = "admin@example.com", Role = UserRole.Admin },
            new() { Id = "therapist-id", Email = "therapist@example.com", Role = UserRole.Therapist }
        ];
        Mock<IAsyncSearch<UserDBModel>> searchMock = new();
        searchMock
            .Setup(search => search.GetRemainingAsync(cancellationToken))
            .ReturnsAsync(models);
        ContextMock
            .Setup(context => context.ScanAsync<UserDBModel>(It.IsAny<IEnumerable<ScanCondition>>()))
            .Returns(searchMock.Object);

        // When: the repository retrieves all users.
        Result<IEnumerable<UserEntity>> result = await Repository.GetAllAsync(cancellationToken);

        // Then: each scanned record is mapped to a domain user without filtering roles.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected the scan to succeed but got '{(result.IsFailure ? result.Error : "N/A")}'");
        Dictionary<string, UserEntity> usersById = result.Value.ToDictionary(user => user.Id);
        Assert.That(usersById.Keys, Is.EquivalentTo(new[] { "user-id", "admin-id", "therapist-id" }),
            "Expected the repository to return all three scanned user records.");
        Assert.That(usersById["user-id"].Role, Is.EqualTo(UserRole.User),
            $"Expected user role {UserRole.User} but got {usersById["user-id"].Role}");
        Assert.That(usersById["admin-id"].Role, Is.EqualTo(UserRole.Admin),
            $"Expected admin role {UserRole.Admin} but got {usersById["admin-id"].Role}");
        Assert.That(usersById["therapist-id"].Role, Is.EqualTo(UserRole.Therapist),
            $"Expected therapist role {UserRole.Therapist} but got {usersById["therapist-id"].Role}");
        ContextMock.Verify(
            context => context.ScanAsync<UserDBModel>(
                It.Is<IEnumerable<ScanCondition>>(conditions => !conditions.Any())),
            Times.Once,
            "Expected one unfiltered scan of user records.");
        searchMock.Verify(
            search => search.GetRemainingAsync(cancellationToken),
            Times.Once,
            "Expected the full scan result to be collected once with the supplied cancellation token.");
        ContextMock.VerifyNoOtherCalls();
        ClientMock.VerifyNoOtherCalls();
        LoggerMock.VerifyNoOtherCalls();
        searchMock.VerifyNoOtherCalls();
    }
}
