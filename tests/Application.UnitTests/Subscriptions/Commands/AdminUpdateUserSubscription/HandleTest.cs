using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;
using VibraHeka.Domain.Commerce.Enums;
using VibraHeka.Domain.Common.Enums;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Subscriptions.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Subscriptions.Commands.AdminUpdateUserSubscription;

/// <summary>
/// Verifies persistence behavior for the subscription update command handler.
/// </summary>
[TestFixture]
[Category("Unit")]
public sealed class AdminUpdateUserSubscriptionCommandHandlerTest : GenericAdminUpdateUserSubscriptionTest
{
    [Test]
    [DisplayName("Should preserve fields omitted from a partial update")]
    public async Task ShouldPreserveFieldsOmittedFromPartialUpdate()
    {
        // Given: an existing subscription and a patch that changes only its order status.
        SubscriptionEntity existingSubscription = BuildSubscription();
        OrderStatus requestedOrderStatus = OrderStatus.Paid;
        SubscriptionRepositoryMock
            .Setup(repository => repository.GetSubscriptionDetailsForUser(UserId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existingSubscription));
        SubscriptionRepositoryMock
            .Setup(repository => repository.SaveSubscriptionAsync(existingSubscription, CancellationToken.None))
            .ReturnsAsync(Result.Success(existingSubscription));
        AdminUpdateUserSubscriptionCommand command = new(
            UserId,
            null,
            null,
            requestedOrderStatus);

        // When: the handler applies the partial update.
        Result<Unit> result = await Handler.Handle(command, CancellationToken.None);

        // Then: only the requested value changes, and the same subscription record is persisted.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got error '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(existingSubscription.Status, Is.EqualTo(requestedOrderStatus),
            $"Expected order status {requestedOrderStatus} but got {existingSubscription.Status}");
        Assert.That(existingSubscription.EndDate,
            Is.EqualTo(new DateTimeOffset(2025, 12, 31, 0, 0, 0, TimeSpan.Zero)),
            $"Expected the original end date to be preserved but got {existingSubscription.EndDate}");
        Assert.That(existingSubscription.SubscriptionStatus, Is.EqualTo(SubscriptionStatus.ToBeCancelled),
            $"Expected subscription status to remain {SubscriptionStatus.ToBeCancelled} but got {existingSubscription.SubscriptionStatus}");
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser(
                It.Is<string>(userId => userId == UserId),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "The existing subscription should be fetched once");
        SubscriptionRepositoryMock.Verify(
            repository => repository.SaveSubscriptionAsync(
                It.Is<SubscriptionEntity>(subscription =>
                    ReferenceEquals(subscription, existingSubscription)
                    && subscription.Status == requestedOrderStatus
                    && subscription.EndDate == new DateTimeOffset(2025, 12, 31, 0, 0, 0, TimeSpan.Zero)
                    && subscription.SubscriptionStatus == SubscriptionStatus.ToBeCancelled),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "The updated existing subscription should be saved once");
        CurrentUserServiceMock.Verify(service => service.UserId, Times.Once,
            "The current administrator should be recorded as the modifier");
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should update each supplied field and save the existing subscription")]
    public async Task ShouldUpdateAllSuppliedFields()
    {
        // Given: an existing subscription and replacement values for all patchable fields.
        SubscriptionEntity existingSubscription = BuildSubscription();
        DateTimeOffset requestedEndDate = new(2026, 6, 15, 0, 0, 0, TimeSpan.Zero);
        SubscriptionStatus requestedSubscriptionStatus = SubscriptionStatus.Active;
        OrderStatus requestedOrderStatus = OrderStatus.Paid;
        SubscriptionRepositoryMock
            .Setup(repository => repository.GetSubscriptionDetailsForUser(UserId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existingSubscription));
        SubscriptionRepositoryMock
            .Setup(repository => repository.SaveSubscriptionAsync(existingSubscription, CancellationToken.None))
            .ReturnsAsync(Result.Success(existingSubscription));
        AdminUpdateUserSubscriptionCommand command = new(
            UserId,
            requestedEndDate,
            requestedSubscriptionStatus,
            requestedOrderStatus);

        // When: the handler executes the update.
        Result<Unit> result = await Handler.Handle(command, CancellationToken.None);

        // Then: all requested fields are updated and the existing record is saved exactly once.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got error '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(existingSubscription.EndDate, Is.EqualTo(requestedEndDate),
            $"Expected end date {requestedEndDate} but got {existingSubscription.EndDate}");
        Assert.That(existingSubscription.SubscriptionStatus, Is.EqualTo(requestedSubscriptionStatus),
            $"Expected subscription status {requestedSubscriptionStatus} but got {existingSubscription.SubscriptionStatus}");
        Assert.That(existingSubscription.Status, Is.EqualTo(requestedOrderStatus),
            $"Expected order status {requestedOrderStatus} but got {existingSubscription.Status}");
        Assert.That(existingSubscription.LastModifiedBy, Is.EqualTo(AdminUserId),
            $"Expected modifier {AdminUserId} but got {existingSubscription.LastModifiedBy}");
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser(
                It.Is<string>(userId => userId == UserId),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "The existing subscription should be fetched once");
        SubscriptionRepositoryMock.Verify(
            repository => repository.SaveSubscriptionAsync(
                It.Is<SubscriptionEntity>(subscription =>
                    ReferenceEquals(subscription, existingSubscription)
                    && subscription.EndDate == requestedEndDate
                    && subscription.SubscriptionStatus == requestedSubscriptionStatus
                    && subscription.Status == requestedOrderStatus),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "The updated existing subscription should be saved once");
        CurrentUserServiceMock.Verify(service => service.UserId, Times.Once,
            "The current administrator should be recorded as the modifier");
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return the save error and make no further repository calls")]
    public async Task ShouldReturnFailureWhenSaveFails()
    {
        // Given: lookup succeeds but persistence returns a known subscription error.
        SubscriptionEntity existingSubscription = BuildSubscription();
        DateTimeOffset requestedEndDate = new(2026, 8, 20, 0, 0, 0, TimeSpan.Zero);
        string expectedError = SubscriptionErrors.ErrorWhileSubscribing;
        SubscriptionRepositoryMock
            .Setup(repository => repository.GetSubscriptionDetailsForUser(UserId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existingSubscription));
        SubscriptionRepositoryMock
            .Setup(repository => repository.SaveSubscriptionAsync(existingSubscription, CancellationToken.None))
            .ReturnsAsync(Result.Failure<SubscriptionEntity>(expectedError));
        AdminUpdateUserSubscriptionCommand command = new(UserId, requestedEndDate, null, null);

        // When: the handler attempts to persist the valid update.
        Result<Unit> result = await Handler.Handle(command, CancellationToken.None);

        // Then: it returns the persistence error without retrying or making subsequent calls.
        Assert.That(result.IsFailure, Is.True,
            $"Expected a failed result but got success: {result.IsSuccess}");
        Assert.That(result.Error, Is.EqualTo(expectedError),
            $"Expected error {expectedError} but got {result.Error}");
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser(
                It.Is<string>(userId => userId == UserId),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "The existing subscription should be fetched once");
        SubscriptionRepositoryMock.Verify(
            repository => repository.SaveSubscriptionAsync(
                It.Is<SubscriptionEntity>(subscription =>
                    ReferenceEquals(subscription, existingSubscription)
                    && subscription.EndDate == requestedEndDate),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "The modified subscription should be saved once without retry");
        CurrentUserServiceMock.Verify(service => service.UserId, Times.Once,
            "The administrator identity should be read once to audit the attempted update");
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should not save when subscription lookup fails")]
    public async Task ShouldNotSaveWhenSubscriptionLookupFails()
    {
        // Given: the repository reports that the user's subscription does not exist.
        SubscriptionRepositoryMock
            .Setup(repository => repository.GetSubscriptionDetailsForUser(UserId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<SubscriptionEntity>(SubscriptionErrors.NoSubscriptionFound));
        AdminUpdateUserSubscriptionCommand command = new(
            UserId,
            new DateTimeOffset(2026, 6, 15, 0, 0, 0, TimeSpan.Zero),
            null,
            null);

        // When: the handler attempts the update.
        Result<Unit> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the lookup error is returned without reading modifier identity or saving a record.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success: {result.IsSuccess}");
        Assert.That(result.Error, Is.EqualTo(SubscriptionErrors.NoSubscriptionFound),
            $"Expected error {SubscriptionErrors.NoSubscriptionFound} but got {result.Error}");
        SubscriptionRepositoryMock.Verify(
            repository => repository.GetSubscriptionDetailsForUser(
                It.Is<string>(userId => userId == UserId),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "The subscription lookup should be attempted once");
        SubscriptionRepositoryMock.Verify(
            repository => repository.SaveSubscriptionAsync(
                It.Is<SubscriptionEntity>(subscription => subscription.UserID == UserId),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Never,
            "No subscription should be saved after a failed lookup");
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
    }
}
