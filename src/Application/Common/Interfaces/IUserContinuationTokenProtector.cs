namespace VibraHeka.Application.Common.Interfaces;

/// <summary>
/// Protects and validates opaque continuation cursors for administrative user pagination.
/// </summary>
public interface IUserContinuationTokenProtector
{
    /// <summary>
    /// Encrypts and authenticates a repository cursor for client-side continuation.
    /// </summary>
    string Protect(string continuationKey);

    /// <summary>
    /// Decrypts a cursor and validates its version, binding, and user-table key shape.
    /// </summary>
    bool TryUnprotect(string token, out string? continuationKey);
}
