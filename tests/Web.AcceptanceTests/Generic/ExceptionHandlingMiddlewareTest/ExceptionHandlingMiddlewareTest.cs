using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using VibraHeka.Application.Common.Exceptions;
using VibraHeka.Web;
using VibraHeka.Web.AcceptanceTests.Generic;
using VibraHeka.Web.Middleware;

namespace VibraHeka.Web.AcceptanceTests.Generic.ExceptionHandlingMiddlewareTest;

[TestFixture]
public class ExceptionHandlingMiddlewareTest : GenericAcceptanceTest<VibraHekaProgram>
{
    [Test]
    public async Task ShouldReturnGenericServerErrorWithoutExceptionDetails()
    {
        // Given
        DefaultHttpContext context = new();
        context.Response.Body = new MemoryStream();
        ExceptionHandlingMiddleware middleware = new(
            _ => throw new InvalidOperationException("sensitive exception details"),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        // When
        await middleware.Invoke(context);

        // Then
        context.Response.Body.Position = 0;
        string responseBody = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError),
            $"Expected status 500 but got {context.Response.StatusCode}");
        Assert.That(responseBody, Does.Contain("\"errorCode\":\"E-999\""),
            $"Expected generic error response but got '{responseBody}'");
        Assert.That(responseBody, Does.Not.Contain("sensitive exception details"),
            $"Expected exception details to be hidden but got '{responseBody}'");
    }

    [Test]
    public async Task ShouldReturnNotAuthorizedCodeWhenUnauthorizedExceptionIsThrown()
    {
        // Given
        DefaultHttpContext context = new();
        context.Response.Body = new MemoryStream();
        ExceptionHandlingMiddleware middleware = new(
            _ => throw new UnauthorizedException(),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        // When
        await middleware.Invoke(context);

        // Then
        context.Response.Body.Position = 0;
        string responseBody = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status403Forbidden),
            $"Expected status 403 but got {context.Response.StatusCode}");
        Assert.That(responseBody, Does.Contain($"\"errorCode\":\"{UserErrors.NotAuthorized}\""),
            $"Expected unauthorized error code but got '{responseBody}'");
    }

    [Test]
    public async Task ShouldKeepValidationFailuresAsBadRequests()
    {
        // Given
        DefaultHttpContext context = new();
        context.Response.Body = new MemoryStream();
        ExceptionHandlingMiddleware middleware = new(
            _ => Task.FromException(new ValidationException(
            [
                new ValidationFailure("UserId", "US-001"),
                new ValidationFailure("RecordingId", "REC-006")
            ])),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        // When
        await middleware.Invoke(context);

        // Then
        context.Response.Body.Position = 0;
        string responseBody = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest),
            $"Expected status 400 but got {context.Response.StatusCode}");
        Assert.That(responseBody, Does.Contain("\"errorCode\":\"US-001\""),
            $"Expected first validation error response but got '{responseBody}'");
        Assert.That(responseBody, Does.Not.Contain("REC-006"),
            $"Expected only the first validation error response but got '{responseBody}'");
    }

    [Test]
    public async Task ShouldReturnGenericErrorWhenValidationExceptionHasNoFailures()
    {
        // Given
        const string validationText = "sensitive validation details";
        DefaultHttpContext context = new();
        context.Response.Body = new MemoryStream();
        ExceptionHandlingMiddleware middleware = new(
            _ => Task.FromException(new ValidationException(validationText)),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        // When
        await middleware.Invoke(context);

        // Then
        context.Response.Body.Position = 0;
        string responseBody = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest),
            $"Expected status 400 but got {context.Response.StatusCode}");
        Assert.That(responseBody, Does.Contain("\"errorCode\":\"E-999\""),
            $"Expected generic validation error response but got '{responseBody}'");
        Assert.That(responseBody, Does.Not.Contain(validationText),
            $"Expected validation details to be hidden but got '{responseBody}'");
    }
}
