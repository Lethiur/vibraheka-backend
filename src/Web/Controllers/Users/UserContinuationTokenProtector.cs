using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Web.Controllers.Users;

/// <summary>
/// Protects user scan cursors so DynamoDB key data is never exposed to API consumers.
/// </summary>
public sealed class UserContinuationTokenProtector : IUserContinuationTokenProtector
{
    private const int PayloadVersion = 1;
    private const int MaximumTokenLength = 16_384;
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(60);
    private readonly ITimeLimitedDataProtector _protector;
    private readonly ICurrentUserService _currentUserService;

    private sealed record CursorPayload(int Version, string AdminUserId, string ContinuationKey);

    /// <summary>
    /// Creates a purpose-specific time-limited protector for administrative user scan cursors.
    /// </summary>
    public UserContinuationTokenProtector(
        IDataProtectionProvider provider,
        ICurrentUserService currentUserService)
    {
        _protector = provider
            .CreateProtector("VibraHeka.Users.AdminUserPage.Cursor.v1")
            .ToTimeLimitedDataProtector();
        _currentUserService = currentUserService;
    }

    /// <summary>
    /// Encrypts and authenticates a repository cursor bound to the current administrator.
    /// </summary>
    public string Protect(string continuationKey)
    {
        string adminUserId = string.IsNullOrWhiteSpace(_currentUserService.UserId)
            ? string.Empty
            : _currentUserService.UserId;
        string serializedPayload = JsonSerializer.Serialize(
            new CursorPayload(PayloadVersion, adminUserId, continuationKey));
        return _protector.Protect(serializedPayload, TokenLifetime);
    }

    /// <summary>
    /// Decrypts a cursor and validates its lifetime, version, user binding, and user-table key shape.
    /// </summary>
    public bool TryUnprotect(string token, out string? continuationKey)
    {
        continuationKey = null;
        if (string.IsNullOrWhiteSpace(token) || token.Length > MaximumTokenLength)
        {
            return false;
        }

        try
        {
            string decrypted = _protector.Unprotect(token);
            CursorPayload? payload = JsonSerializer.Deserialize<CursorPayload>(decrypted);
            if (payload is null
                || payload.Version != PayloadVersion
                || string.IsNullOrWhiteSpace(payload.ContinuationKey))
            {
                return false;
            }

            string expectedAdminUserId = string.IsNullOrWhiteSpace(_currentUserService.UserId)
                ? string.Empty
                : _currentUserService.UserId;
            if (!string.Equals(payload.AdminUserId, expectedAdminUserId, StringComparison.Ordinal))
            {
                return false;
            }

            using JsonDocument document = JsonDocument.Parse(payload.ContinuationKey);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || root.EnumerateObject().Count() != 1
                || !root.TryGetProperty("Id", out JsonElement id)
                || id.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(id.GetString()))
            {
                return false;
            }

            continuationKey = payload.ContinuationKey;
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
