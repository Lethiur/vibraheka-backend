using System.ComponentModel;
using System.Net;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Web.Catalog.Recordings.Controllers;

namespace VibraHeka.Web.AcceptanceTests.Catalog;

/// <summary>
/// Acceptance tests for DELETE /api/v1/recordings/{recordingId}.
/// Tests that require authentication use Cognito and therefore require AWS to be available.
/// </summary>
[TestFixture]
public sealed class DeleteRecordingTest : GenericRecordingsTest
{
    
    #region Authentication Tests

    [Test]
    [DisplayName("Should return 401 when no authentication token is provided")]
    public async Task ShouldReturn401WhenNoAuthenticationToken()
    {
        // Given: no authentication token is set on the client
        RemoveAuthHeader();
        
        // When: calling the delete endpoint without a bearer token
        // Then: the response should be 401 Unauthorized
        await PerformCallAndExpectStatusCode(() => InvokeDeleteRecordingEndpoint(Guid.NewGuid()),
            HttpStatusCode.Unauthorized);
    }

    #endregion

    #region Validation Tests (CA1 — requires AWS/Cognito for auth)

    [Test]
    [DisplayName("Should return 400 with REC-002 when recordingId is not a valid GUID")]
    public async Task ShouldReturn400WithInvalidRecordingIdErrorWhenRecordingIdIsNotAValidGuid()
    {
        // Given: an authenticated admin and a recording ID with an invalid GUID format
        await AuthenticateAsNewAdmin();
        
        // When: calling the delete endpoint with an invalid recording ID
        // Then: the response should be 400 Bad Request with InvalidRecordingId error
        await PerformCallAndExpectError(() => InvokeDeleteRecordingEndpoint(Guid.Empty), RecordingErrors.InvalidRecordingId);
      
    }

    #endregion

    #region Not Found Tests (CA2 — requires AWS)

    [Test]
    [DisplayName("Should return 404 with REC-001 when recording does not exist in DynamoDB")]
    public async Task ShouldReturn404WithNotFoundErrorWhenRecordingDoesNotExist()
    {
        // Given: an authenticated admin and a valid GUID that does not correspond to any recording
        await AuthenticateAsNewAdmin();

        // When: calling the delete endpoint with a non-existent recording ID
        // Then: the response should be 404 Not Found with NotFound error
        await PerformCallAndExpectStatusCode(() => InvokeDeleteRecordingEndpoint(Guid.Parse( Guid.NewGuid().ToString())), HttpStatusCode.NotFound);
    }

    #endregion

    #region Happy Path Tests (CA3 — requires AWS)

    [Test]
    [DisplayName("Should return 204 NoContent when an existing recording is successfully deleted")]
    public async Task ShouldReturn204NoContentWhenRecordingIsSuccessfullyDeleted()
    {
        // Given: an admin uploads a recording
        await AuthenticateAsNewAdmin();

        CreateRecordingResponse performUploadRecordingAdminEndpoint = await PerformUploadRecordingAdminEndpoint(BuildValidBody());
        
        // When: deleting the uploaded recording
        // Then: the response should be 204 NoContent with no body
        
        await PerformDeleteRecording(performUploadRecordingAdminEndpoint.Id);
    }

    #endregion
}


