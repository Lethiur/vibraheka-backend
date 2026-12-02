using System.Net.Http.Json;
using NMoneys;
using VibraHeka.Web.Catalog.Recordings.Controllers;

namespace VibraHeka.Web.AcceptanceTests.Catalog;

/// <summary>
/// Helpers para construir cuerpos de petición JSON de grabaciones.
/// Para autenticación y registro usar los métodos heredados de <see cref="Generic.GenericAcceptanceTest{TAppClass}"/>.
/// </summary>
public abstract class GenericRecordingsTest : GenericCatalogAcceptanceTest
{
    public const string DeleteRecordingEndpointTemplate = "/api/v1/catalog/recordings/admin/{0}";
    public const string GetRecordingDownloadUrlEndpointTemplate = "/api/v1/catalog/recordings/{0}/download-url";
    public const string GetRecordingsAdminEndpoint = "/api/v1/catalog/recordings/admin";
    public const string UploadRecordingAdminEndpoint = "/api/v1/catalog/recordings/admin";
    private const string GetUserRecordingsEndpoint = "/api/v1/catalog/recordings/all";

    protected Task<HttpResponseMessage> InvokeDeleteRecordingEndpoint(Guid recordingId) =>
        Client.DeleteAsync(string.Format(DeleteRecordingEndpointTemplate, recordingId));
    
    protected Task<HttpResponseMessage> InvokeGetRecordingDownloadUrlEndpoint(Guid recordingId) =>
        Client.GetAsync(string.Format(GetRecordingDownloadUrlEndpointTemplate, recordingId));
    
    protected Task<HttpResponseMessage> InvokeGetRecordingsAdminEndpoint() =>
        Client.GetAsync(GetRecordingsAdminEndpoint);

    protected Task<HttpResponseMessage> InvokeUploadRecordingAdminEndpoint(CreateRecordingRequest request) =>
        Client.PutAsJsonAsync(UploadRecordingAdminEndpoint, request);
    
    protected Task<HttpResponseMessage> InvokeGetUserRecordingsEndpoint() =>
        Client.GetAsync(GetUserRecordingsEndpoint);
    
    protected Task<CreateRecordingResponse> PerformUploadRecordingAdminEndpoint(CreateRecordingRequest request) => 
        PerformCallAndRetrieveContent<CreateRecordingResponse>(() => InvokeUploadRecordingAdminEndpoint(request));
    
    protected Task PerformDeleteRecording(Guid recordingId) => 
        PerformCallAndExpectStatusCode(() => InvokeDeleteRecordingEndpoint(recordingId), System.Net.HttpStatusCode.NoContent);
    
    protected Task<GetRecordingDownloadUrlResponse> PerformGetRecordingDownloadUrl(Guid recordingId) =>
        PerformCallAndRetrieveContent<GetRecordingDownloadUrlResponse>(() => InvokeGetRecordingDownloadUrlEndpoint(recordingId));
    
    protected Task<GetRecordingsResponse> PerformGetUserRecordingsEndpoint() =>
        PerformCallAndRetrieveContent<GetRecordingsResponse>(InvokeGetUserRecordingsEndpoint);

    protected CreateRecordingRequest BuildValidBody() => BuildBody();

    protected CreateRecordingRequest BuildPremiumBody() => BuildBody(tier: RecordingTier.Premium);

    protected CreateRecordingRequest BuildBody(
        string name = "Sesion de meditacion",
        string description = "Descripcion valida de la sesion de meditacion guiada",
        RecordingType type = RecordingType.Meditacion,
        RecordingTier tier = RecordingTier.Free)
    {
        CreateRecordingRequest request = new()
        {
            Name = name,
            Description = description,
            Type = type,
            Tier = tier,
            Price = 15m,
            Currency = nameof(CurrencyIsoCode.EUR)
        };

        return request;
    }

  
}
