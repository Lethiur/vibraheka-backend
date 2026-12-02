using System.Net;
using VibraHeka.Web.Subscriptions;
using VibraHeka.Web.AcceptanceTests.Generic;

namespace VibraHeka.Web.AcceptanceTests.Subscription;

public abstract class GenericSubscriptionAcceptanceTest : GenericAcceptanceTest<VibraHekaProgram>
{
    protected const string SubscriptionsEndpoint = "/api/v1/subscriptions";
    protected const string ReactivateSubscriptionEndpoint = "/api/v1/subscriptions/reactivate";
    protected const string SubscriptionPortalEndpoint = "/api/v1/subscriptions/details";

    protected Task<HttpResponseMessage> InvokeSubscribe() =>
        Client.PutAsync(SubscriptionsEndpoint, null);

    protected Task<HttpResponseMessage> InvokeGetSubscriptionDetails() =>
        Client.GetAsync(SubscriptionsEndpoint);

    protected Task<HttpResponseMessage> InvokeCancelSubscription() =>
        Client.PatchAsync(SubscriptionsEndpoint, null);

    protected Task<HttpResponseMessage> InvokeReactivateSubscription() =>
        Client.PatchAsync(ReactivateSubscriptionEndpoint, null);

    protected Task<HttpResponseMessage> InvokeGetSubscriptionPortal() =>
        Client.GetAsync(SubscriptionPortalEndpoint);

    protected Task<SubscriptionResponse> PerformSubscribe() =>
        PerformCallAndRetrieveContent<SubscriptionResponse>(InvokeSubscribe);

    protected Task<SubscriptionDetailsResponse> PerformGetSubscriptionDetails() =>
        PerformCallAndRetrieveContent<SubscriptionDetailsResponse>(InvokeGetSubscriptionDetails);

    protected Task PerformCancelSubscription() =>
        PerformCallAndExpectStatusCode(InvokeCancelSubscription, HttpStatusCode.NoContent);

    protected Task PerformReactivateSubscription() =>
        PerformCallAndExpectStatusCode(InvokeReactivateSubscription, HttpStatusCode.NoContent);

    protected Task<SubscriptionPortalResponse> PerformGetSubscriptionPortal() =>
        PerformCallAndRetrieveContent<SubscriptionPortalResponse>(InvokeGetSubscriptionPortal);
}
