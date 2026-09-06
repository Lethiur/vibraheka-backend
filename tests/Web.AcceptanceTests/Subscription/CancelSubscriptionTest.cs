using System.Net;
using NUnit.Framework;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Infrastructure.Exceptions;

namespace VibraHeka.Web.AcceptanceTests.Subscription;

[TestFixture]
public class CancelSubscriptionTest : GenericSubscriptionAcceptanceTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenNotAuthenticated()
    {
        // Given: no authenticated user context.
        RemoveAuthHeader();

        // When: invoking subscription cancellation.
        // Then: endpoint should reject with unauthorized.
        await PerformCallAndExpectStatusCode(InvokeCancelSubscription, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenUserHasNoSubscription()
    {
        // Given: an authenticated user without a persisted subscription.
        await AuthenticateAsNewUser();

        // When: invoking subscription cancellation.
        // Then: service should map the missing subscription error.
        await PerformCallAndExpectError(InvokeCancelSubscription, SubscriptionErrors.NoSubscriptionFound);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenStripeCancellationFailsForExistingSubscription()
    {
        // Given: an authenticated user with persisted subscription using a non-real external subscription id.
        await AuthenticateAsNewUser();
        await PerformSubscribe();
        

        // When: requesting cancellation for that subscription.
        // Then: cancellation should fail with mapped stripe infrastructure error.
        await PerformCallAndExpectError(
            InvokeCancelSubscription,
            InfrastructureSubscriptionErrors.StripeError);
    }
}
