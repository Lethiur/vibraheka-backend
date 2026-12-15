using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;
using VibraHeka.Domain.Commerce.Enums;
using VibraHeka.Domain.Common.Enums;
using VibraHeka.Domain.Entities;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.FunctionalTests.Subscriptions.Commands.AdminUpdateUserSubscription;

/// <summary>
/// Exercises the handler's persisted update flow with the subscription repository boundary.
/// </summary>
[TestFixture]
[Category("Functional")]
public sealed class AdminUpdateUserSubscriptionCommandHandlerTest
    : GenericAdminUpdateUserSubscriptionFunctionalTest
{
    [Test]
    [DisplayName("Should persist a partial subscription patch without replacing omitted values")]
    public async Task ShouldPersistPartialPatchAndPreserveOmittedValues()
    {
        // Given: an existing subscription and a patch that supplies only a new end date.
        SubscriptionEntity existingSubscription = new()
        {
            SubscriptionID = "subscription-functional-789",
            UserID = UserId,
            EndDate = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero),
            SubscriptionStatus = SubscriptionStatus.ToBeCancelled,
            Status = OrderStatus.PendingPayment,
            ExternalSubscriptionID = "external-functional-subscription",
            LastModifiedBy = "previous-admin"
        };
        DateTimeOffset requestedEndDate = new(2028, 1, 1, 0, 0, 0, TimeSpan.Zero);
        SubscriptionRepositoryMock
            .Setup(repository => repository.GetSubscriptionDetailsForUser(UserId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existingSubscription));
        SubscriptionRepositoryMock
            .Setup(repository => repository.SaveSubscriptionAsync(existingSubscription, CancellationToken.None))
            .ReturnsAsync(Result.Success(existingSubscription));
        AdminUpdateUserSubscriptionCommand command = new(UserId, requestedEndDate, null, null);

        // When: the command handler processes the partial patch.
        Result<Unit> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the patch succeeds, persists the existing record, and retains every omitted value.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got error '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(existingSubscription.EndDate, Is.EqualTo(requestedEndDate),
            $"Expected end date {requestedEndDate} but got {existingSubscription.EndDate}");
        Assert.That(existingSubscription.SubscriptionStatus, Is.EqualTo(SubscriptionStatus.ToBeCancelled),
            $"Expected omitted subscription status to remain {SubscriptionStatus.ToBeCancelled} but got {existingSubscription.SubscriptionStatus}");
        Assert.That(existingSubscription.Status, Is.EqualTo(OrderStatus.PendingPayment),
            $"Expected omitted order status to remain {OrderStatus.PendingPayment} but got {existingSubscription.Status}");
        Assert.That(existingSubscription.ExternalSubscriptionID, Is.EqualTo("external-functional-subscription"),
            $"Expected external ID to be preserved but got {existingSubscription.ExternalSubscriptionID}");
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
                    && subscription.SubscriptionStatus == SubscriptionStatus.ToBeCancelled
                    && subscription.Status == OrderStatus.PendingPayment),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "The existing subscription should be persisted once with only the requested field changed");
        CurrentUserServiceMock.Verify(service => service.UserId, Times.Once,
            "The active administrator should be recorded as the modifier");
        SubscriptionRepositoryMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
    }
}
