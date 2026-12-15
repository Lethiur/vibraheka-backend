using System.Net;
using System.Text.Json;
using CSharpFunctionalExtensions;
using NUnit.Framework;
using VibraHeka.Domain.Common.Interfaces.Subscription;
using VibraHeka.Domain.Entities;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;
using DomainOrderStatus = VibraHeka.Domain.Commerce.Enums.OrderStatus;
using DomainSubscriptionStatus = VibraHeka.Domain.Common.Enums.SubscriptionStatus;

namespace VibraHeka.Web.AcceptanceTests.Subscription.AdminGetUserSubscription;

/// <summary>
/// Verifies the minimal administrative subscription GET response and its authorization and not-found behavior.
/// </summary>
[TestFixture]
[Category("Acceptance")]
public sealed class AdminGetUserSubscriptionTest : GenericAdminGetUserSubscriptionAcceptanceTest
{
    private string? SubscriptionTargetUserId;

    [TearDown]
    public async Task CleanupSubscriptionRecord()
    {
        // Remove the directly seeded subscription so this acceptance test leaves no subscription row behind.
        if (SubscriptionTargetUserId is null)
        {
            return;
        }

        ISubscriptionRepository subscriptionRepository = GetObjectFromFactory<ISubscriptionRepository>();
        Result<SubscriptionEntity> subscription =
            await subscriptionRepository.GetSubscriptionDetailsForUser(
                SubscriptionTargetUserId,
                CancellationToken.None);
        if (subscription.IsSuccess)
        {
            await subscriptionRepository.DeleteSubscriptionForUser(subscription.Value, CancellationToken.None);
        }

        SubscriptionTargetUserId = null;
    }

    [Test]
    [DisplayName("Should return exactly the four administrative subscription fields")]
    public async Task ShouldReturnMinimalSubscriptionDetails()
    {
        // Given: a test subscription seeded directly without invoking any payment-provider workflow.
        await AuthenticateAsNewUser();
        string userId = GetuserID().ToString();
        SubscriptionTargetUserId = userId;
        Result<SubscriptionEntity> seededSubscription = await SeedSubscription(
            userId,
            DomainSubscriptionStatus.ToBeCancelled,
            DomainOrderStatus.PendingPayment);
        Assert.That(seededSubscription.IsSuccess, Is.True,
            $"Expected the subscription seed to succeed but got '{(seededSubscription.IsFailure ? seededSubscription.Error : "N/A")}'");
        SubscriptionEntity expectedSubscription = seededSubscription.Value;

        await AuthenticateAsNewAdmin();

        // When: an administrator requests the subscription record for that user.
        HttpResponseMessage response = await InvokeAdminGetUserSubscription(userId);

        // Then: the API returns both dates and exactly the two status fields.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK),
            $"Expected HTTP {(int)HttpStatusCode.OK} but got {(int)response.StatusCode}");
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement payload = document.RootElement;
        string[] propertyNames = payload.EnumerateObject()
            .Select(property => property.Name)
            .ToArray();
        Assert.That(propertyNames, Is.EquivalentTo(new[] { "startDate", "endDate", "subscriptionStatus", "orderStatus" }),
            $"Expected exactly four subscription properties but got '{string.Join(", ", propertyNames)}'");
        Assert.That(payload.GetProperty("startDate").GetDateTimeOffset(), Is.EqualTo(expectedSubscription.StartDate),
            $"Expected start date {expectedSubscription.StartDate} but got {payload.GetProperty("startDate").GetDateTimeOffset()}");
        Assert.That(payload.GetProperty("endDate").GetDateTimeOffset(), Is.EqualTo(expectedSubscription.EndDate),
            $"Expected end date {expectedSubscription.EndDate} but got {payload.GetProperty("endDate").GetDateTimeOffset()}");
        Assert.That(payload.GetProperty("subscriptionStatus").GetString(), Is.EqualTo("toBeCancelled"),
            $"Expected subscription status 'toBeCancelled' but got '{payload.GetProperty("subscriptionStatus").GetString()}'");
        Assert.That(payload.GetProperty("orderStatus").GetString(), Is.EqualTo("pendingPayment"),
            $"Expected order status 'pendingPayment' but got '{payload.GetProperty("orderStatus").GetString()}'");
    }

    [Test]
    [DisplayName("Should return not found when the requested user has no subscription")]
    public async Task ShouldReturnNotFoundWhenSubscriptionIsAbsent()
    {
        // Given: an authenticated administrator and a user ID with no subscription record.
        await AuthenticateAsNewAdmin();
        string userIdWithoutSubscription = Guid.NewGuid().ToString();

        // When: the administrator requests that user's subscription.
        HttpResponseMessage response = await InvokeAdminGetUserSubscription(userIdWithoutSubscription);

        // Then: the domain no-subscription error maps to HTTP 404.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound),
            $"Expected HTTP {(int)HttpStatusCode.NotFound} but got {(int)response.StatusCode}");
    }

    [Test]
    [DisplayName("Should forbid a non-administrator from reading a subscription")]
    public async Task ShouldForbidNonAdministrator()
    {
        // Given: an authenticated regular user with no administrator role.
        await AuthenticateAsNewUser();
        string targetUserId = Guid.NewGuid().ToString();

        // When: the user calls the administrator-only subscription route.
        HttpResponseMessage response = await InvokeAdminGetUserSubscription(targetUserId);

        // Then: the existing authorization pipeline denies the request before lookup.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden),
            $"Expected HTTP {(int)HttpStatusCode.Forbidden} but got {(int)response.StatusCode}");
    }
}
