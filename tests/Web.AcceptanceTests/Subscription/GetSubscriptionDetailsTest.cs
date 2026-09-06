using System.Net;
using NUnit.Framework;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Web.Subscriptions;

namespace VibraHeka.Web.AcceptanceTests.Subscription;

[TestFixture]
public class GetSubscriptionDetailsTest : GenericSubscriptionAcceptanceTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenNotAuthenticated()
    {
        // Given: no authenticated user.
        RemoveAuthHeader();

        // When: requesting subscription details.
        // Then: endpoint returns unauthorized.
        await PerformCallAndExpectStatusCode(InvokeGetSubscriptionDetails, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenUserHasNoSubscription()
    {
        // Given: an authenticated user without subscription rows.
        await AuthenticateAsNewUser();

        // When: requesting current subscription details.
        // Then: error mapping should be NoSubscriptionFound.
        await PerformCallAndExpectError(
            InvokeGetSubscriptionDetails,
            SubscriptionErrors.NoSubscriptionFound);
    }

    [Test]
    public async Task ShouldReturnSubscriptionDetailsWhenSubscriptionExists()
    {
        // Given: an authenticated user that already started the subscription flow.
        await AuthenticateAsNewUser();
        await PerformSubscribe();

        // When: requesting subscription details.
        // Then: the details DTO should be returned successfully.
        SubscriptionDetailsResponse entity = await PerformGetSubscriptionDetails();
        Assert.That(entity.CheckoutSessionUrl, Is.Not.Null.And.Not.Empty);
        Assert.That(entity.CheckoutSessionExpiresAt, Is.GreaterThan(DateTimeOffset.UtcNow.AddHours(-1)));
    }
}
