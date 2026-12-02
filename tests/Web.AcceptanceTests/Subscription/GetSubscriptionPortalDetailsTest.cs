using System.Net;
using NUnit.Framework;
using VibraHeka.Web.Subscriptions;

namespace VibraHeka.Web.AcceptanceTests.Subscription;

[TestFixture]
public class GetSubscriptionPortalDetailsTest : GenericSubscriptionAcceptanceTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenNotAuthenticated()
    {
        // Given: no authentication token.
        RemoveAuthHeader();

        // When: requesting billing portal details.
        // Then: the endpoint should reject the request.
        await PerformCallAndExpectStatusCode(InvokeGetSubscriptionPortal, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenAuthenticatedUserHasNoCustomerId()
    {
        // Given: an authenticated user that has not started a subscription yet.
        await AuthenticateAsNewUser();

        // When: requesting billing portal url without customer id.
        // Then: the endpoint should return a mapped bad request error.
        await PerformCallAndExpectStatusCode(InvokeGetSubscriptionPortal, HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task ShouldReturnPortalUrlWhenAuthenticatedUserHasCustomer()
    {
        // Given: an authenticated user with a customer in Stripe after starting subscription flow.
        await AuthenticateAsNewUser();
        await PerformSubscribe();

        // When: requesting the billing portal url.
        // Then: the endpoint should return a valid portal url.
        SubscriptionPortalResponse entity = await PerformGetSubscriptionPortal();
        
        Assert.That(entity.Url, Is.Not.Null.And.Not.Empty);
        Assert.That(entity.Url.StartsWith("https://billing.stripe.com/"), Is.True);
    }
}
