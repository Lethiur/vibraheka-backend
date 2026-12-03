using System.ComponentModel;
using System.Net;
using CSharpFunctionalExtensions;
using Infrastructure.Rest.Client.Zoom;
using Infrastructure.Rest.Client.Zoom.Errors;
using Infrastructure.Rest.Client.Zoom.Models;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;

namespace VibraHeka.Infrastructure.Rest.Client.UnitTests.Zoom.ZoomApiClientTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class UpdateMeetingAsyncTest : GenericZoomApiClientTest
{
    private sealed class ThrowingHttpMessageHandler(Exception exceptionToThrow) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(exceptionToThrow);
    }

    [Test]
    [DisplayName("Should send PATCH request with per-request Bearer header and return Success on 204 NoContent")]
    public async Task ShouldSendPatchAndReturnSuccessOnNoContent()
    {
        FakeHandler.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.NoContent));

        ZoomUpdateMeetingRequest request = new()
        {
            Topic = "Updated Event",
            Agenda = "Updated Agenda",
            StartTimeUtc = DateTimeOffset.UtcNow.AddDays(2),
            DurationInMinutes = 45,
            Timezone = "Europe/Madrid"
        };

        Result<Unit> result = await ApiClient.UpdateMeetingAsync(ValidAuthToken, 123456789L, request, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(FakeHandler.RequestCount, Is.EqualTo(1));
        Assert.That(FakeHandler.CapturedRequests[0].Method, Is.EqualTo(HttpMethod.Patch));
        Assert.That(FakeHandler.CapturedRequests[0].RequestUri!.AbsolutePath, Is.EqualTo("/v2/meetings/123456789"));
        Assert.That(FakeHandler.CapturedRequests[0].Headers.Authorization?.Scheme, Is.EqualTo("Bearer"));
        Assert.That(FakeHandler.CapturedRequests[0].Headers.Authorization?.Parameter, Is.EqualTo(ValidAuthToken));
    }

    [Test]
    [DisplayName("Should return Z-006 when Zoom PATCH fails")]
    public async Task ShouldReturnZ006WhenPatchFails()
    {
        FakeHandler.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("{\"message\":\"Invalid request\"}")
        });

        Result<Unit> result = await ApiClient.UpdateMeetingAsync(
            ValidAuthToken,
            123456789L,
            new ZoomUpdateMeetingRequest { Topic = "Test" },
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(ZoomErrors.FailedToUpdateMeeting));
    }

    [Test]
    [DisplayName("Should return Z-006 when HttpMessageHandler throws HttpRequestException")]
    public async Task ShouldReturnZ006WhenHttpRequestExceptionIsThrown()
    {
        using ThrowingHttpMessageHandler throwingHandler = new(new HttpRequestException("Network failure"));
        using HttpClient httpClient = new(throwingHandler);
        ZoomApiClient client = new(NullLogger<ZoomApiClient>.Instance, httpClient);

        Result<Unit> result = await client.UpdateMeetingAsync(
            ValidAuthToken,
            123456789L,
            new ZoomUpdateMeetingRequest { Topic = "Test" },
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(ZoomErrors.FailedToUpdateMeeting));
    }
}
