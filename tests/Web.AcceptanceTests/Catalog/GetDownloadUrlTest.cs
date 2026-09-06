using System.ComponentModel;
using System.Net;
using CSharpFunctionalExtensions;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Commerce.Enums;
using VibraHeka.Domain.Common.Enums;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Web.Catalog.Recordings.Controllers;

namespace VibraHeka.Web.AcceptanceTests.Catalog;

[TestFixture]
public sealed class GetDownloadUrlTest : GenericRecordingsTest
{

    [Test]
    [DisplayName("Should return 401 when no authentication token is provided")]
    public async Task ShouldReturn401WhenNoAuthenticationToken()
    {
        // Given: no authentication token is set on the client
        RemoveAuthHeader();

        // When: calling the download-url endpoint without a bearer token
        // Then: the response should be 401 Unauthorized
        await PerformCallAndExpectStatusCode(() => InvokeGetRecordingDownloadUrlEndpoint(Guid.NewGuid()),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    [DisplayName("Should return 200 with non-empty URL when recording exists")]
    public async Task ShouldReturn200WithNonEmptyUrlWhenRecordingExists()
    {
        // Given: an admin user uploads a recording
        await AuthenticateAsNewAdmin();
        CreateRecordingResponse uploadEntity = await PerformUploadRecordingAdminEndpoint(BuildValidBody());
        
        Assert.That(uploadEntity.Id, Is.Not.Null,
            $"Expected a non-null recording result after upload but got: '{uploadEntity.Id}'");

        // When: requesting the download URL for the uploaded recording
        GetRecordingDownloadUrlResponse response = await PerformGetRecordingDownloadUrl(uploadEntity.Id);

        // Then: the response should be 200 OK
        Assert.That(
            response.DownloadUrl,
            Is.Not.Null.And.Not.Empty,
            $"Expected a non-empty DownloadUrl but got: '{response.DownloadUrl}'");
    }

    [Test]
    [DisplayName("Should return 404 when recording does not exist")]
    public async Task ShouldReturn404WhenRecordingDoesNotExist()
    {
        // Given: an authenticated user and a recording ID that does not exist in the system
        await AuthenticateAsNewUser();

        // When: requesting the download URL for the non-existent recording
        // Then: the response should be 404 Not Found
        await PerformCallAndExpectStatusCode(() => InvokeGetRecordingDownloadUrlEndpoint(Guid.NewGuid()), HttpStatusCode.NotFound);
    }

    [Test]
    [DisplayName("Should return 400 with invalid recording ID error when recording ID is not a valid GUID")]
    public async Task ShouldReturn400WhenRecordingIdIsNotAValidGuid()
    {
        // Given: an authenticated user and a recording ID that is not a valid GUID
        await AuthenticateAsNewAdmin();

        // When: requesting the download URL with an invalid recording ID format
        // Then: the response should be 400 Bad Request with InvalidRecordingId error
        await PerformCallAndExpectError(() => InvokeGetRecordingDownloadUrlEndpoint(Guid.Empty), RecordingErrors.InvalidRecordingId);
    }

    [Test]
    [DisplayName("Should return 400 with subscription error when premium recording, and user has no subscription")]
    public async Task ShouldReturn400WhenPremiumRecordingAndUserHasNoSubscription()
    {
        // Given: an admin uploads a premium recording
        await AuthenticateAsNewAdmin();
        CreateRecordingResponse uploadEntity = await PerformUploadRecordingAdminEndpoint(BuildPremiumBody());
        
        // And: a regular user with no subscription authenticates
        await AuthenticateAsNewUser();
        
        // When: the user without subscription requests the download URL for the premium recording
        // Then: the response should be 400 BadRequest, no subscription found error propagated
        await PerformCallAndExpectError(() => InvokeGetRecordingDownloadUrlEndpoint(uploadEntity.Id), SubscriptionErrors.NoSubscriptionFound);
    }

    [Test]
    [DisplayName("Should return 400 with REC-003 when premium recording and user subscription is not active")]
    public async Task ShouldReturn400WhenPremiumRecordingAndSubscriptionIsNotActive()
    {
        // Given: an admin uploads a premium recording
        await AuthenticateAsNewAdmin();
        CreateRecordingResponse uploadEntity = await PerformUploadRecordingAdminEndpoint(BuildPremiumBody());

        // Given: a regular user registers, logs in and has an inactive (inactive) subscription
        await AuthenticateAsNewUser();
        Guid userId = GetuserID();
        
        Result<SubscriptionEntity> seedResult =
            await SeedSubscription(userId.ToString(), SubscriptionStatus.Cancelled, OrderStatus.Cancelled);
        Assert.That(seedResult.IsSuccess, Is.True,
            $"Subscription seeding should succeed but got error: '{(seedResult.IsFailure ? seedResult.Error : "N/A")}'");
        
        // When: the user with an inactive subscription requests the download URL for the premium recording
        // Then: the response should be 400 BadRequest with OnlyForSubscribers error
        await PerformCallAndExpectError(() => InvokeGetRecordingDownloadUrlEndpoint(uploadEntity.Id), RecordingErrors.OnlyForSubscribers);
        
    }

    [Test]
    [DisplayName("Should return 200 with non-empty URL when premium recording and user has active subscription")]
    public async Task ShouldReturn200WhenPremiumRecordingAndSubscriptionIsActive()
    {
        // Given: an admin uploads a premium recording
        await AuthenticateAsNewAdmin();
        CreateRecordingResponse uploadEntity = await PerformUploadRecordingAdminEndpoint(BuildPremiumBody());
        
        // And: a regular user registers, logs in and has an active subscription
        await AuthenticateAsNewUser();
        Guid userId = GetuserID();
        
        Result<SubscriptionEntity> seedResult =
            await SeedSubscription(userId.ToString(), SubscriptionStatus.Active, OrderStatus.Paid);
        
        Assert.That(seedResult.IsSuccess, Is.True,
            $"Subscription seeding should succeed but got error: '{(seedResult.IsFailure ? seedResult.Error : "N/A")}'");
        
        // When: the user with an active subscription requests the download URL for the premium recording
        // Then: the response should be 200 OK with a non-empty download URL
        GetRecordingDownloadUrlResponse urlEntity = await PerformGetRecordingDownloadUrl(uploadEntity.Id);
        
        Assert.That(
            urlEntity.DownloadUrl,
            Is.Not.Null.And.Not.Empty,
            $"Expected a non-empty DownloadUrl for active subscriber but got: '{urlEntity.DownloadUrl}'");
    }
}
