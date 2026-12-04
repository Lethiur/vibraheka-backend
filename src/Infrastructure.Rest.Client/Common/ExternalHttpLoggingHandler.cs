using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Rest.Client.Common;

/// <summary>
/// HTTP delegating handler that logs outgoing external HTTP requests with sanitized URIs,
/// response statuses with execution duration, and truncated error response bodies.
/// </summary>
public class ExternalHttpLoggingHandler(ILogger<ExternalHttpLoggingHandler> logger) : DelegatingHandler
{
    private const int MaxErrorBodyLength = 1000;
    private const string RedactedValue = "[REDACTED]";

    private static readonly string[] SensitiveQueryKeys =
    [
        "token",
        "secret",
        "code",
        "key",
        "password",
        "account_id"
    ];

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        string sanitizedUri = SanitizeUri(request.RequestUri);
        logger.LogInformation(
            "Outgoing external HTTP request {Method} {Uri}",
            request.Method,
            sanitizedUri);

        Stopwatch stopwatch = Stopwatch.StartNew();

        try
        {
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken);
            stopwatch.Stop();

            if (response.IsSuccessStatusCode)
            {
                logger.LogInformation(
                    "External HTTP response {Method} {Uri} -> {StatusCode} in {ElapsedMs}ms",
                    request.Method,
                    sanitizedUri,
                    (int)response.StatusCode,
                    stopwatch.ElapsedMilliseconds);
                return response;
            }

            string responseBody = await ReadSanitizedErrorBodyAsync(request.RequestUri, response, cancellationToken);
            logger.LogError(
                "External HTTP error {Method} {Uri} -> {StatusCode} in {ElapsedMs}ms. Response: {ResponseBody}",
                request.Method,
                sanitizedUri,
                (int)response.StatusCode,
                stopwatch.ElapsedMilliseconds,
                responseBody);

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(
                ex,
                "External HTTP request {Method} {Uri} failed with exception after {ElapsedMs}ms",
                request.Method,
                sanitizedUri,
                stopwatch.ElapsedMilliseconds);
            throw;
        }
    }

    private static async Task<string> ReadSanitizedErrorBodyAsync(
        Uri? requestUri,
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        string? rawUri = requestUri?.OriginalString;
        if (rawUri != null && rawUri.Contains("/oauth/token", StringComparison.OrdinalIgnoreCase))
        {
            return RedactedValue;
        }

        if (response.Content == null)
        {
            return string.Empty;
        }

        try
        {
            await response.Content.LoadIntoBufferAsync(cancellationToken);
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            return body.Length > MaxErrorBodyLength
                ? body[..MaxErrorBodyLength]
                : body;
        }
        catch
        {
            return "[Unreadable]";
        }
    }

    private static string SanitizeUri(Uri? uri)
    {
        if (uri == null)
        {
            return string.Empty;
        }

        string rawUri = uri.OriginalString;
        int queryIndex = rawUri.IndexOf('?', StringComparison.Ordinal);
        if (queryIndex < 0)
        {
            return rawUri;
        }

        string basePath = rawUri[..queryIndex];
        string queryPart = rawUri[(queryIndex + 1)..];
        if (string.IsNullOrEmpty(queryPart))
        {
            return basePath;
        }

        string fragment = string.Empty;
        int fragmentIndex = queryPart.IndexOf('#', StringComparison.Ordinal);
        if (fragmentIndex >= 0)
        {
            fragment = queryPart[fragmentIndex..];
            queryPart = queryPart[..fragmentIndex];
        }

        string[] pairs = queryPart.Split('&', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < pairs.Length; i++)
        {
            int eqIndex = pairs[i].IndexOf('=', StringComparison.Ordinal);
            string rawKey = eqIndex >= 0 ? pairs[i][..eqIndex] : pairs[i];
            string decodedKey = Uri.UnescapeDataString(rawKey);
            if (IsSensitiveQueryKey(decodedKey))
            {
                pairs[i] = eqIndex >= 0 ? $"{rawKey}={RedactedValue}" : RedactedValue;
            }
        }

        return $"{basePath}?{string.Join("&", pairs)}{fragment}";
    }

    private static bool IsSensitiveQueryKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        return SensitiveQueryKeys.Any(sensitive => key.Contains(sensitive, StringComparison.OrdinalIgnoreCase));
    }
}
