namespace SailNexus.Services.Users;

/// <summary>
/// W2-2: refresh-token issuance, rotation, and revocation. Implements
/// the OAuth 2.0 rotation-with-reuse-detection pattern over a
/// SHA-256-hashed token store. Raw tokens are returned to the caller
/// exactly once and never persisted; lookups happen by hash.
/// </summary>
public interface IRefreshTokenStore
{
    /// <summary>
    /// Mint a new refresh token, persist its hash, and return the raw
    /// token to the caller. Caller delivers the raw token to the client;
    /// every subsequent lookup hashes the presented token and queries
    /// by that hash.
    /// </summary>
    Task<IssuedRefreshToken> IssueAsync(
        string aspNetUserId,
        TimeSpan ttl,
        Guid? familyId = null,
        string? ipAddress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomic "consume old, issue new" — the canonical rotation step.
    /// On reuse (token already consumed) the entire family is revoked
    /// and the result reports <see cref="RefreshRotationStatus.ReuseDetected"/>.
    /// On expiry, revoked, or unknown returns the matching status.
    /// </summary>
    Task<RefreshRotationResult> RotateAsync(
        string presentedRawToken,
        TimeSpan ttl,
        string? ipAddress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revoke a specific record (e.g. logout). Idempotent.
    /// </summary>
    Task RevokeAsync(string presentedRawToken, string reason, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revoke every active record for a user — admin reset, account
    /// disable, "log me out everywhere".
    /// </summary>
    Task<int> RevokeAllForUserAsync(string aspNetUserId, string reason, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revoke every record sharing a family id. Called automatically by
    /// <see cref="RotateAsync"/> when reuse is detected; also exposed for
    /// manual session kill.
    /// </summary>
    Task<int> RevokeFamilyAsync(Guid familyId, string reason, CancellationToken cancellationToken = default);

    /// <summary>
    /// S19: the distinct family ids of the user's live refresh tokens (not revoked, not
    /// consumed, not expired). Each family is one signed-in session, so this is how
    /// sign-out-others and change-password reach a session that has no session row.
    /// With <paramref name="issuedAtOrBeforeUtc"/>, only families whose live token was issued at
    /// or before that instant are returned (sign-out-others from a caller whose own family is
    /// unknown: every family it can safely reach is older than its access token).
    /// </summary>
    Task<IReadOnlyList<Guid>> GetActiveFamilyIdsAsync(string aspNetUserId, DateTime? issuedAtOrBeforeUtc = null, CancellationToken cancellationToken = default);
}

/// <summary>Result of <see cref="IRefreshTokenStore.IssueAsync"/>.</summary>
public sealed record IssuedRefreshToken(string RawToken, Guid FamilyId, DateTime ExpiresAt);

/// <summary>Outcome of <see cref="IRefreshTokenStore.RotateAsync"/>.</summary>
public sealed record RefreshRotationResult(
    RefreshRotationStatus Status,
    IssuedRefreshToken? NewToken,
    string? AspNetUserId);

public enum RefreshRotationStatus
{
    Rotated,
    Unknown,
    Expired,
    Revoked,
    ReuseDetected,
}
