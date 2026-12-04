using System.Collections;
using System.Reflection;

namespace VibraHeka.Web.Filters;

/// <summary>
/// Sanitizes controller action arguments and response payloads prior to logging,
/// redacting sensitive fields, summarizing streams/files, and bounding recursion and collection sizes.
/// </summary>
public static class LogDataSanitizer
{
    private const int MaxDepth = 3;
    private const int MaxCollectionItems = 20;
    private const string RedactedValue = "[REDACTED]";

    private static readonly string[] SensitiveKeywords =
    [
        "password",
        "token",
        "secret",
        "code",
        "authorization",
        "apikey",
        "key",
        "card",
        "cvv",
        "pin",
        "credential"
    ];

    /// <summary>
    /// Sanitizes an action arguments dictionary for structured logging.
    /// </summary>
    /// <param name="arguments">The raw action arguments dictionary.</param>
    /// <returns>A sanitized copy safe for structured logging.</returns>
    public static Dictionary<string, object?> SanitizeArguments(IDictionary<string, object?>? arguments)
    {
        Dictionary<string, object?> sanitized = new();
        if (arguments == null || arguments.Count == 0)
        {
            return sanitized;
        }

        foreach (KeyValuePair<string, object?> kvp in arguments)
        {
            if (kvp.Value is CancellationToken)
            {
                continue;
            }

            sanitized[kvp.Key] = IsSensitiveName(kvp.Key)
                ? RedactedValue
                : SanitizeValue(kvp.Value, 0);
        }

        return sanitized;
    }

    /// <summary>
    /// Sanitizes an arbitrary value for structured logging.
    /// </summary>
    /// <param name="value">The value to sanitize.</param>
    /// <param name="depth">Current recursion depth.</param>
    /// <returns>A log-safe representation of the value.</returns>
    public static object? SanitizeValue(object? value, int depth = 0)
    {
        if (value == null || value is CancellationToken)
        {
            return null;
        }

        if (value is IFormFile formFile)
        {
            return SummarizeFormFile(formFile);
        }

        if (value is Stream stream)
        {
            return SummarizeStream(stream);
        }

        if (IsScalarValue(value))
        {
            return value;
        }

        if (depth >= MaxDepth)
        {
            return value.GetType().Name;
        }

        if (value is IDictionary dictionary)
        {
            return SanitizeDictionary(dictionary, depth);
        }

        if (value is IEnumerable enumerable)
        {
            return SanitizeEnumerable(enumerable, depth);
        }

        return SanitizeObjectProperties(value, depth);
    }

    private static bool IsSensitiveName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return SensitiveKeywords.Any(keyword => name.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsScalarValue(object value)
    {
        Type type = value.GetType();
        return type.IsPrimitive
               || type.IsEnum
               || value is string
               || value is decimal
               || value is DateTime
               || value is DateTimeOffset
               || value is TimeSpan
               || value is DateOnly
               || value is TimeOnly
               || value is Guid
               || value is Uri;
    }

    private static object SummarizeFormFile(IFormFile formFile)
    {
        try
        {
            return new
            {
                formFile.FileName,
                formFile.ContentType,
                formFile.Length
            };
        }
        catch
        {
            return "IFormFile([Unreadable])";
        }
    }

    private static string SummarizeStream(Stream stream)
    {
        bool canRead = false;
        string length = "N/A";
        try
        {
            canRead = stream.CanRead;
            if (stream.CanSeek)
            {
                length = stream.Length.ToString();
            }
        }
        catch
        {
            length = "N/A";
        }

        return $"Stream(CanRead={canRead}, Length={length})";
    }

    private static Dictionary<string, object?> SanitizeDictionary(IDictionary dictionary, int depth)
    {
        Dictionary<string, object?> result = new();
        int count = 0;

        try
        {
            foreach (DictionaryEntry entry in dictionary)
            {
                if (count >= MaxCollectionItems)
                {
                    break;
                }

                string key = entry.Key?.ToString() ?? string.Empty;
                result[key] = IsSensitiveName(key)
                    ? RedactedValue
                    : SanitizeValue(entry.Value, depth + 1);
                count++;
            }
        }
        catch
        {
            return result;
        }

        return result;
    }

    private static List<object?> SanitizeEnumerable(IEnumerable enumerable, int depth)
    {
        List<object?> items = [];
        int count = 0;

        try
        {
            foreach (object? item in enumerable)
            {
                if (count >= MaxCollectionItems)
                {
                    break;
                }

                if (item is CancellationToken)
                {
                    continue;
                }

                items.Add(SanitizeValue(item, depth + 1));
                count++;
            }
        }
        catch
        {
            return items;
        }

        return items;
    }

    private static object SanitizeObjectProperties(object value, int depth)
    {
        try
        {
            PropertyInfo[] properties = value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
            Dictionary<string, object?> result = new();

            foreach (PropertyInfo property in properties)
            {
                if (!property.CanRead || property.GetIndexParameters().Length > 0)
                {
                    continue;
                }

                if (property.PropertyType == typeof(CancellationToken))
                {
                    continue;
                }

                if (IsSensitiveName(property.Name))
                {
                    result[property.Name] = RedactedValue;
                    continue;
                }

                try
                {
                    object? propertyValue = property.GetValue(value);
                    if (propertyValue is CancellationToken)
                    {
                        continue;
                    }

                    result[property.Name] = SanitizeValue(propertyValue, depth + 1);
                }
                catch
                {
                    result[property.Name] = "[Unreadable]";
                }
            }

            return result;
        }
        catch
        {
            return value.GetType().Name;
        }
    }
}
