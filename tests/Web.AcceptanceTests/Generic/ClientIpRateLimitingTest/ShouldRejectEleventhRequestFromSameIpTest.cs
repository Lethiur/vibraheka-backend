using System.Net;
using NUnit.Framework;
using VibraHeka.Application.Common.Exceptions;

namespace VibraHeka.Web.AcceptanceTests.Generic.ClientIpRateLimitingTest;

[TestFixture]
public class ShouldRejectEleventhRequestFromSameIpTest : GenericClientIpRateLimitingTest
{
    [Test]
    public async Task ShouldRejectEleventhRequestFromSameIp()
    {
        // Given
        const string clientIp = "192.0.2.10";

        // When
        for (int requestNumber = 1; requestNumber <= 10; requestNumber++)
        {
            using HttpResponseMessage response = await SendRequestAsync(clientIp);
            Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.TooManyRequests),
                $"Expected request {requestNumber} to be accepted but got {response.StatusCode}");
        }

        using HttpResponseMessage rejectedResponse = await SendRequestAsync(clientIp);
        string responseBody = await rejectedResponse.Content.ReadAsStringAsync();

        // Then
        Assert.That(rejectedResponse.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests),
            $"Expected the eleventh request to be rejected but got {rejectedResponse.StatusCode}");
        Assert.That(responseBody, Does.Contain($"\"errorCode\":\"{AppErrors.RateLimitExceeded}\""),
            $"Expected rate-limit error code but got '{responseBody}'");
    }
}
