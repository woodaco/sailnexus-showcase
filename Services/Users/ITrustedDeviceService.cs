using SailNexus.DTOs.Users;

namespace SailNexus.Services.Users;

/// <summary>
/// Trusted-device ("Remember this device") subsystem. Issues opaque
/// cookie tokens at MFA validation time and validates them on
/// subsequent logins so the user can skip the MFA challenge from a
/// known device for the lifetime of the cookie.
/// </summary>
public interface ITrustedDeviceService
{
    /// <summary>
    /// Generate a fresh cryptographically random token, store its
    /// SHA-256 hash with the given TTL, and return the raw token to
    /// the caller. The caller is responsible for setting the cookie
    /// on the HTTP response — the service never touches Set-Cookie
    /// directly so it remains usable from non-HTTP contexts.
    /// </summary>
    Task<string> RegisterAsync(
        string userId,
        string? userAgent,
        string? ipAddress,
        TimeSpan ttl,
        CancellationToken ct = default);

    /// <summary>
    /// Hash the supplied raw token, look it up, and return true iff a
    /// row exists, belongs to <paramref name="userId"/>, has not
    /// expired, and has not been revoked. Bumps LastUsedAt on hit.
    /// </summary>
    Task<bool> IsTrustedAsync(string userId, string rawToken, CancellationToken ct = default);

    /// <summary>
    /// Active (non-expired, non-revoked) trusted devices for the user,
    /// most-recently-used first.
    /// </summary>
    Task<IReadOnlyList<TrustedDeviceDto>> ListAsync(string userId, CancellationToken ct = default);

    /// <summary>
    /// Soft-revoke a single device. Returns false if the row doesn't
    /// exist or doesn't belong to <paramref name="userId"/>.
    /// </summary>
    Task<bool> RevokeAsync(string userId, Guid deviceId, CancellationToken ct = default);

    /// <summary>
    /// Soft-revoke every active trusted device for the user. Returns
    /// the number of rows revoked.
    /// </summary>
    Task<int> RevokeAllAsync(string userId, CancellationToken ct = default);
}
