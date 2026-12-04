using System.ComponentModel;
using System.Net;
using System.Text;
using Infrastructure.Rest.Client.Common;
using Microsoft.Extensions.Logging;
using Moq;
using VibraHeka.Infrastructure.Rest.Client.UnitTests.Helpers;

namespace VibraHeka.Infrastructure.Rest.Client.UnitTests.Common;

[TestFixture]
public sealed class ExternalHttpLoggingHandlerTest
{
    private Mock<ILogger<ExternalHttpLoggingHandler>> _loggerMock = default!;
    private FakeHttpMessageHandler _fakeInnerHandler = default!;
    private ExternalHttpLoggingHandler _loggingHandler = default!;
    private HttpClient _httpClient = default!;

    [SetUp]
    public void SetUp()
    {
        _loggerMock = new Mock<ILogger<ExternalHttpLoggingHandler>>();
        _loggerMock.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        _fakeInnerHandler = new FakeHttpMessageHandler();
        _loggingHandler = new ExternalHttpLoggingHandler(_loggerMock.Object)
        {
            InnerHandler = _fakeInnerHandler
        };
        _httpClient = new HttpClient(_loggingHandler);
    }

    [TearDown]
    public void TearDown()
    {
        _httpClient.Dispose();
        _loggingHandler.Dispose();
        _fakeInnerHandler.Dispose();
    }

    [Test]
    [DisplayName("Should log information and redact sensitive query parameters on 2xx response")]
    public async Task ShouldLogInformationAndRedactSensitiveQueryParamsOnSuccessResponse()
    {
        // Given
        const string requestUri =
            "https://api.zoom.us/v2/users/me/meetings?token=secret-token&secret=my-secret&code=auth-code&key=api-key&password=my-password&account_id=acct-123&page=2";
        _fakeInnerHandler.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"id\":123}", Encoding.UTF8, "application/json")
        });

        // When
        HttpResponseMessage response = await _httpClient.GetAsync(requestUri);

        // Then
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        VerifyLog(
            _loggerMock,
            LogLevel.Information,
            Times.Exactly(2),
            message =>
                message.Contains("token=[REDACTED]") &&
                message.Contains("secret=[REDACTED]") &&
                message.Contains("code=[REDACTED]") &&
                message.Contains("key=[REDACTED]") &&
                message.Contains("password=[REDACTED]") &&
                message.Contains("account_id=[REDACTED]") &&
                message.Contains("page=2") &&
                !message.Contains("secret-token") &&
                !message.Contains("my-secret") &&
                !message.Contains("auth-code") &&
                !message.Contains("api-key") &&
                !message.Contains("my-password") &&
                !message.Contains("acct-123"));

        VerifyLog(_loggerMock, LogLevel.Error, Times.Never());
    }

    [Test]
    [DisplayName("Should log error with body and keep response content readable downstream on 4xx response")]
    public async Task ShouldLogErrorWithBodyAndPreserveResponseContentOn4xxResponse()
    {
        // Given
        const string errorBody = "{\"code\":300,\"message\":\"Invalid meeting request\"}";
        _fakeInnerHandler.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(errorBody)))
        });

        // When
        HttpResponseMessage response = await _httpClient.GetAsync("https://api.zoom.us/v2/meetings");
        string downstreamBody = await response.Content.ReadAsStringAsync();

        // Then
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(downstreamBody, Is.EqualTo(errorBody));

        VerifyLog(
            _loggerMock,
            LogLevel.Information,
            Times.Once(),
            message => message.Contains("Outgoing external HTTP request"));
        VerifyLog(
            _loggerMock,
            LogLevel.Error,
            Times.Once(),
            message => message.Contains("400") && message.Contains(errorBody));
    }

    [Test]
    [DisplayName("Should truncate logged error body to 1000 chars while preserving full body downstream on 5xx response")]
    public async Task ShouldTruncateLoggedErrorBodyAndPreserveFullResponseContentOn5xxResponse()
    {
        // Given
        string longErrorBody = new('x', 1200);
        string expectedTruncatedPrefix = longErrorBody[..1000];
        string longerThanLimit = longErrorBody[..1001];

        _fakeInnerHandler.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(longErrorBody)))
        });

        // When
        HttpResponseMessage response = await _httpClient.GetAsync("https://api.zoom.us/v2/meetings");
        string downstreamBody = await response.Content.ReadAsStringAsync();

        // Then
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        Assert.That(downstreamBody, Is.EqualTo(longErrorBody));

        VerifyLog(
            _loggerMock,
            LogLevel.Error,
            Times.Once(),
            message =>
                message.Contains("500") &&
                message.Contains(expectedTruncatedPrefix) &&
                !message.Contains(longerThanLimit));
    }

    [Test]
    [DisplayName("Should redact error body when request path contains /oauth/token")]
    public async Task ShouldRedactErrorBodyWhenPathContainsOauthToken()
    {
        // Given
        const string sensitiveErrorBody = "{\"error\":\"invalid_client\",\"access_token\":\"sensitive-token-value\"}";
        _fakeInnerHandler.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent(sensitiveErrorBody, Encoding.UTF8, "application/json")
        });

        // When
        HttpResponseMessage response = await _httpClient.PostAsync(
            "https://zoom.us/oauth/token?grant_type=account_credentials&account_id=acct-secret",
            new StringContent(string.Empty));
        string downstreamBody = await response.Content.ReadAsStringAsync();

        // Then
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(downstreamBody, Is.EqualTo(sensitiveErrorBody));

        VerifyLog(
            _loggerMock,
            LogLevel.Information,
            Times.Once(),
            message => message.Contains("account_id=[REDACTED]") && !message.Contains("acct-secret"));
        VerifyLog(
            _loggerMock,
            LogLevel.Error,
            Times.Once(),
            message =>
                message.Contains("401") &&
                message.Contains("[REDACTED]") &&
                !message.Contains("sensitive-token-value") &&
                !message.Contains("invalid_client"));
    }

    [Test]
    [DisplayName("Should log error and rethrow when inner handler throws HttpRequestException")]
    public void ShouldLogErrorAndRethrowWhenInnerHandlerThrowsHttpRequestException()
    {
        // Given
        HttpRequestException expectedException = new("Connection refused");
        using ThrowingHttpMessageHandler throwingHandler = new(expectedException);
        using ExternalHttpLoggingHandler loggingHandler = new(_loggerMock.Object)
        {
            InnerHandler = throwingHandler
        };
        using HttpClient client = new(loggingHandler);

        // When
        HttpRequestException? thrown = Assert.ThrowsAsync<HttpRequestException>(async () =>
            await client.GetAsync("https://api.zoom.us/v2/meetings?token=should-not-leak"));

        // Then
        Assert.That(thrown, Is.SameAs(expectedException));

        VerifyLog(
            _loggerMock,
            LogLevel.Information,
            Times.Once(),
            message => message.Contains("token=[REDACTED]") && !message.Contains("should-not-leak"));
        VerifyLog(
            _loggerMock,
            LogLevel.Error,
            Times.Once(),
            message => message.Contains("token=[REDACTED]") && !message.Contains("should-not-leak"),
            expectedException);
    }

    private static void VerifyLog(
        Mock<ILogger<ExternalHttpLoggingHandler>> loggerMock,
        LogLevel level,
        Times times,
        Func<string, bool>? messagePredicate = null,
        Exception? expectedException = null)
    {
        loggerMock.Verify(
            x => x.Log(
                level,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => messagePredicate == null || messagePredicate(v.ToString() ?? string.Empty)),
                It.Is<Exception?>(ex => ReferenceEquals(ex, expectedException)),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            times);
    }

    private sealed class ThrowingHttpMessageHandler(Exception exceptionToThrow) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromException<HttpResponseMessage>(exceptionToThrow);
        }
    }
}
