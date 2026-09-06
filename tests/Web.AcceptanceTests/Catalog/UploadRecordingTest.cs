using System.Net;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Web.Catalog.Recordings.Controllers;

namespace VibraHeka.Web.AcceptanceTests.Catalog;

[TestFixture]
public class UploadRecordingTest : GenericRecordingsTest
{
    [Test]
    public async Task ShouldReturn401WhenNoAuthenticationToken()
    {
        // Given: no authentication token is set on the client
        RemoveAuthHeader();

        // When: calling the upload endpoint without a bearer token
        // Then: the response should be 401 Unauthorized
        await PerformCallAndExpectStatusCode(
            () => InvokeUploadRecordingAdminEndpoint(BuildValidBody()),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldReturn401WhenAuthenticatedAsNonAdminUser()
    {
        // Given: a regular (non-admin) user registered and authenticated
        await AuthenticateAsNewUser();

        // When: calling the upload endpoint
        HttpResponseMessage response = await InvokeUploadRecordingAdminEndpoint(BuildValidBody());

        // Then: the response should be 401 or 403 because the user is not an admin
        bool isAccessDenied =
            response.StatusCode == HttpStatusCode.Unauthorized ||
            response.StatusCode == HttpStatusCode.Forbidden;

        Assert.That(isAccessDenied, Is.True,
            $"Expected 401 or 403 when non-admin user calls upload endpoint, but got {(int)response.StatusCode} {response.StatusCode}");
    }

    [Test]
    public async Task ShouldReturn200WithRecordingIdAndUploadUrlWhenAdminSubmitsValidMetadata()
    {
        // Given: an admin user registered and authenticated
        await AuthenticateAsNewAdmin();

        // When: calling the upload endpoint with valid JSON metadata
        CreateRecordingResponse entity = await PerformCallAndRetrieveContent<CreateRecordingResponse>(
            () => InvokeUploadRecordingAdminEndpoint(BuildValidBody()));

        // Then: the response body should contain a non-empty RecordingId and UploadUrl
        Assert.That(entity.Id, Is.Not.Null.And.Not.Empty,
            $"Expected a non-empty RecordingId but got: '{entity.Id}'");
        Assert.That(entity.UploadUrl, Is.Not.Null,
            $"Expected a non-empty UploadUrl but got: '{entity.UploadUrl}'");
    }

    [Test]
    public async Task ShouldReturn400WithInvalidNameErrorWhenNameIsEmpty()
    {
        // Given: an authenticated admin
        await AuthenticateAsNewAdmin();

        // When: calling the upload endpoint with an empty name
        // Then: the response should be 400 Bad Request with InvalidName error
        await PerformCallAndExpectError(
            () => InvokeUploadRecordingAdminEndpoint(BuildBody(name: "")),
            RecordingErrors.InvalidName);
    }

    [Test]
    public async Task ShouldReturn400WithInvalidDescriptionErrorWhenDescriptionIsEmpty()
    {
        // Given: an authenticated admin
        await AuthenticateAsNewAdmin();

        // When: calling the upload endpoint with an empty description
        // Then: the response should be 400 Bad Request with InvalidDescription error
        await PerformCallAndExpectError(
            () => InvokeUploadRecordingAdminEndpoint(BuildBody(description: "")),
            RecordingErrors.InvalidDescription);
    }

    [Test]
    public async Task ShouldReturn400WithInvalidTypeErrorWhenTypeIsOutOfRange()
    {
        // Given: an authenticated admin
        await AuthenticateAsNewAdmin();

        // When: calling the upload endpoint with an invalid type value
        // Then: the response should be 400 Bad Request with InvalidType error
        await PerformCallAndExpectError(
            () => InvokeUploadRecordingAdminEndpoint(BuildBody(type: (RecordingType)999)),
            RecordingErrors.InvalidType);
    }
}
