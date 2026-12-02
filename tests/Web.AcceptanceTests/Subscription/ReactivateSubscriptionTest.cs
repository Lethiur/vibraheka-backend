using System.Net;
using NUnit.Framework;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Infrastructure.Exceptions;
using OrderStatus = VibraHeka.Domain.Commerce.Enums.OrderStatus;
using SubscriptionStatus = VibraHeka.Domain.Common.Enums.SubscriptionStatus;

namespace VibraHeka.Web.AcceptanceTests.Subscription;

[TestFixture]
public class ReactivateSubscriptionTest : GenericSubscriptionAcceptanceTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenNotAuthenticated()
    {
        // Given: no authentication token is attached to the request.
        RemoveAuthHeader();

        // When: calling the reactivate subscription endpoint.
        // Then: the endpoint rejects the call as unauthorized.
        await PerformCallAndExpectStatusCode(InvokeReactivateSubscription, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenUserHasNoSubscription()
    {
        // Given: an authenticated user without any persisted subscription.
        await AuthenticateAsNewUser();

        // When: attempting to reactivate a subscription.
        // Then: the operation fails with no-subscription error mapping.
        await PerformCallAndExpectError(
            InvokeReactivateSubscription,
            SubscriptionErrors.NoSubscriptionFound);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenSubscriptionIsNotMarkedAsToBeCancelled()
    {
        // Given: an authenticated user with a subscription already active (first ensure branch).
        await AuthenticateAsNewUser();
        await PerformSubscribe();

        // When: requesting reactivation.
        // Then: the service blocks reactivation as already active.
        await PerformCallAndExpectError(
            InvokeReactivateSubscription,
            SubscriptionErrors.SubscriptionIsActive);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenSubscriptionOrderStatusIsPaymentFailed()
    {
        // Given: an authenticated user with ToBeCancelled + PaymentFailed (second ensure branch).
        await AuthenticateAsNewUser();
        await SeedSubscription( GetuserID().ToString(), SubscriptionStatus.ToBeCancelled, OrderStatus.Failed);

        // When: requesting reactivation.
        // Then: the service maps it as canceled and rejects reactivation.
        await PerformCallAndExpectError(
            InvokeReactivateSubscription,
            SubscriptionErrors.SubscriptionIsCancelled);
    }
    
    [Test]
    public async Task ShouldReturnBadRequestWhenStripeReactivationFailsAfterEnsureChecks()
    {
        // Given: a subscription that passes ensure checks but has fake external id that Stripe will reject.
        await AuthenticateAsNewUser();
        await SeedSubscription( GetuserID().ToString(), SubscriptionStatus.ToBeCancelled, OrderStatus.Draft);
        
        // When: attempting to reactivate subscription.
        // Then: operation fails with stripe infrastructure mapping.
        await PerformCallAndExpectError(
            InvokeReactivateSubscription,
            InfrastructureSubscriptionErrors.StripeError);
    }
}
