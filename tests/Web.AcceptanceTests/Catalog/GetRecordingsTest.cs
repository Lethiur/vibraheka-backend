using System.Net;
using NUnit.Framework;
using VibraHeka.Web.Catalog.Recordings.Controllers;

namespace VibraHeka.Web.AcceptanceTests.Catalog;

[TestFixture]
public sealed class GetRecordingsTest : GenericRecordingsTest
{
    [Test]
    public async Task ShouldReturn401WhenNoAuthenticationToken()
    {
        // Given: no authentication token is set on the client
        RemoveAuthHeader();

        // When: calling the GET recordings endpoint without a bearer token
        // Then: the response should be 401 Unauthorized
        await PerformCallAndExpectStatusCode(InvokeGetRecordingsAdminEndpoint, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldReturn200WhenAuthenticatedAsNonAdminUser()
    {
        // Given: a regular (non-admin) user registered and authenticated
        // Note: GET /api/v1/recordings uses [Authorize] only (no role restriction),
        // so any authenticated user — admin or not — is allowed to call this endpoint.
        await AuthenticateAsNewUser();

        // When: calling the GET recordings endpoint
        await PerformCallAndExpectStatusCode(InvokeGetUserRecordingsEndpoint, HttpStatusCode.OK);

        // Then: the response should be 200 OK because any authenticated user has read access
    }

    [Test]
    public async Task ShouldReturn200WhenAuthenticatedAsAdmin()
    {
        // Given: an admin user registered and authenticated
        await AuthenticateAsNewAdmin();

        // When: calling the GET recordings endpoint
        await PerformCallAndExpectStatusCode(InvokeGetRecordingsAdminEndpoint, HttpStatusCode.OK);

        // Then: the response should be 200 OK
    }

    [Test]
    public async Task ShouldReturnSuccessTrueWithValidCollectionWhenAdminAuthenticated()
    {
        // Given: an admin user registered and authenticated
        await AuthenticateAsNewAdmin();

        // When: calling the GET recordings endpoint
        AdminGetRecordingResponse entity =
            await PerformCallAndRetrieveContent<AdminGetRecordingResponse>(InvokeGetRecordingsAdminEndpoint);

        // Then: the content should be a non-null recordings collection
        List<ExtendedRecordingDTO> recordings = entity.Recordings;

        Assert.That(recordings, Is.Not.Null,
            "Expected a non-null recordings collection in the response content but got null");
    }
}
