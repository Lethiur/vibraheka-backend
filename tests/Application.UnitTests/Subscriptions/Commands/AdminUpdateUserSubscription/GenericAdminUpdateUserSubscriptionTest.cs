using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;
using VibraHeka.Domain.Commerce.Enums;
using VibraHeka.Domain.Common.Enums;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Common.Interfaces.Subscription;
using VibraHeka.Domain.Entities;

namespace VibraHeka.Application.UnitTests.Subscriptions.Commands.AdminUpdateUserSubscription;

/// <summary>
/// Provides shared repository mocks and valid subscription data for administrative update tests.
/// </summary>
public abstract class GenericAdminUpdateUserSubscriptionTest
{
    protected const string UserId = "subscription-user-123";
    protected const string AdminUserId = "admin-user-456";
    protected Mock<ISubscriptionRepository> SubscriptionRepositoryMock = default!;
    protected Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    protected AdminUpdateUserSubscriptionCommandHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        SubscriptionRepositoryMock = new Mock<ISubscriptionRepository>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        CurrentUserServiceMock.Setup(service => service.UserId).Returns(AdminUserId);

        Handler = new AdminUpdateUserSubscriptionCommandHandler(
            SubscriptionRepositoryMock.Object,
            CurrentUserServiceMock.Object,
            NullLogger<AdminUpdateUserSubscriptionCommandHandler>.Instance);
    }

    /// <summary>
    /// Builds a persisted-looking subscription with distinct values to detect accidental overwrites.
    /// </summary>
    protected SubscriptionEntity BuildSubscription() =>
        new()
        {
            SubscriptionID = "subscription-789",
            UserID = UserId,
            StartDate = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
            EndDate = new DateTimeOffset(2025, 12, 31, 0, 0, 0, TimeSpan.Zero),
            ExternalSubscriptionItemID = "item-external-123",
            ExternalSubscriptionID = "subscription-external-123",
            ExternalCustomerID = "customer-external-123",
            CheckoutSessionUrl = "https://checkout.example.test/session",
            CheckoutSessionExpiresAt = new DateTimeOffset(2025, 2, 1, 0, 0, 0, TimeSpan.Zero),
            Status = OrderStatus.PendingPayment,
            SubscriptionStatus = SubscriptionStatus.ToBeCancelled,
            Created = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
            CreatedBy = "original-creator",
            LastModified = new DateTimeOffset(2025, 1, 2, 0, 0, 0, TimeSpan.Zero),
            LastModifiedBy = "original-modifier"
        };
}
