using FluentValidation;
using VibraHeka.Application.Common.Exceptions;
using VibraHeka.Web.Catalog.Recordings.Controllers;

namespace VibraHeka.Web.Middleware;

/// <summary>
/// Middleware for handling exceptions during the request pipeline.
/// Captures unhandled exceptions that occur during the processing of HTTP requests
/// and converts them into appropriate HTTP responses.
/// </summary>
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    /// <summary>
    /// Processes an HTTP request by invoking the next delegate in the middleware pipeline.
    /// Captures any unhandled exceptions that occur during the request processing and passes
    /// them to the exception handler for generating an appropriate HTTP response.
    /// </summary>
    /// <param name="context">The context of the current HTTP request being processed.</param>
    /// <returns>A task that represents the asynchronous operation of processing the HTTP request.</returns>
    public async Task Invoke(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
            await HandleExceptionAsync(context, ex);
        }
    }

    /// <summary>
    /// Writes a status-specific error response, keeping validation failures as bad requests
    /// and hiding details from unexpected server exceptions.
    /// </summary>
    /// <param name="context">The context of the current HTTP request.</param>
    /// <param name="exception">The exception that was thrown during request processing.</param>
    /// <returns>A task that represents writing the appropriate HTTP error response.</returns>
    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        if (exception is UnauthorizedException)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return context.Response.WriteAsJsonAsync(
                new BadRequestResponse { ErrorCode = UserErrors.NotAuthorized },
                CancellationToken.None);
        }

        if (exception is ValidationException validationException)
        {
            context.Response.StatusCode = 400;
            return context.Response.WriteAsJsonAsync(
                new BadRequestResponse
                {
                    ErrorCode = validationException.Errors.FirstOrDefault()?.ErrorMessage ?? AppErrors.GenericError
                },
                CancellationToken.None);
        }

        context.Response.StatusCode = 500;
        return context.Response.WriteAsJsonAsync(
            new BadRequestResponse { ErrorCode = AppErrors.GenericError },
            CancellationToken.None);
    }
}
