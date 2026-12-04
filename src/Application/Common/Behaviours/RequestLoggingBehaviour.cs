using System.Diagnostics;
using FluentValidation;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Common.Exceptions;

namespace VibraHeka.Application.Common.Behaviours;

/// <summary>
/// MediatR pipeline behavior that logs request execution lifecycle, duration, functional failures,
/// validation/authorization rejections, and unhandled exceptions.
/// </summary>
/// <typeparam name="TRequest">The MediatR request type.</typeparam>
/// <typeparam name="TResponse">The response type returned by the request handler.</typeparam>
public class RequestLoggingBehaviour<TRequest, TResponse>(
    ILogger<RequestLoggingBehaviour<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    /// <inheritdoc />
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        string requestName = typeof(TRequest).Name;
        logger.LogDebug("Executing MediatR request {RequestName}", requestName);

        Stopwatch stopwatch = Stopwatch.StartNew();

        try
        {
            TResponse response = await next(cancellationToken);
            stopwatch.Stop();

            if (response is CSharpFunctionalExtensions.IResult { IsFailure: true })
            {
                string error = response is CSharpFunctionalExtensions.IError<string> stringError
                    ? stringError.Error
                    : response.ToString() ?? "Unknown failure";

                logger.LogWarning(
                    "MediatR request {RequestName} failed after {ElapsedMs}ms with error: {Error}",
                    requestName,
                    stopwatch.ElapsedMilliseconds,
                    error);
            }
            else
            {
                logger.LogInformation(
                    "MediatR request {RequestName} succeeded in {ElapsedMs}ms",
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }

            return response;
        }
        catch (Exception ex) when (ex is ValidationException or UnauthorizedException)
        {
            stopwatch.Stop();
            logger.LogWarning(
                ex,
                "MediatR request {RequestName} rejected after {ElapsedMs}ms: {Message}",
                requestName,
                stopwatch.ElapsedMilliseconds,
                ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(
                ex,
                "Unhandled exception in MediatR request {RequestName} after {ElapsedMs}ms: {Message}",
                requestName,
                stopwatch.ElapsedMilliseconds,
                ex.Message);
            throw;
        }
    }
}
