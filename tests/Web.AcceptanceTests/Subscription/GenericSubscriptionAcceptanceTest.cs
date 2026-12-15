using System.Net;
using System.Net.Http.Json;
using VibraHeka.Web.AcceptanceTests.Generic;
using VibraHeka.Web.Subscriptions;

namespace VibraHeka.Web.AcceptanceTests.Subscription;

public abstract class GenericSubscriptionAcceptanceTest : GenericAcceptanceTest<VibraHekaProgram>
{
    protected const string SubscriptionsEndpoint = "/api/v1/subscriptions";
    protected const string ReactivateSubscriptionEndpoint = "/api/v1/subscriptions/reactivate";
    protected const string SubscriptionPortalEndpoint = "/api/v1/subscriptions/details";
    protected const string AdminUserSubscriptionEndpoint = "/api/v1/subscriptions/admin/users";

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

    /// <summary>
    /// Sends the partial administrator subscription update request for a selected user.
    /// </summary>
    protected Task<HttpResponseMessage> InvokeAdminUpdateUserSubscription<TRequest>(string userId, TRequest request)
        where TRequest : notnull =>
        Client.PatchAsJsonAsync($"{AdminUserSubscriptionEndpoint}/{userId}/subscription", request);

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
