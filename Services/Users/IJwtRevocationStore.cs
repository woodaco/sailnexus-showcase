namespace SailNexus.Services.Users;

/// <summary>
/// W2-3: server-side access-token revocation. Two scopes:
///
/// <para><b>Per-session</b> — <see cref="RevokeSessionAsync"/> (S18) marks a
/// session id (the <c>sid</c> claim, which is the session's refresh-token
/// family id) revoked for the longest access-token lifetime. Every access
/// token that session ever minted dies at once, so logout and session revoke
/// end exactly one device. It replaces the old per-<c>jti</c> blacklist, which
/// could only ever kill the one token a caller happened to present.</para>
///
/// <para><b>Per-user (cutoff)</b> — <see cref="RevokeAllForUserAsync"/>
/// records a "tokens issued at or before T are invalid" marker for a user.
/// <see cref="GetUserRevocationCutoffAsync"/> reads it back. Every JWT
/// the auth middleware validates carries an <c>iat</c> (issued-at) claim;
/// if <c>iat &lt;= cutoff</c> the token is rejected. This is how
/// password change, refresh-reuse detection, admin force-logout, and
/// "log out everywhere" globally invalidate every outstanding access token
/// without the server having to enumerate them.</para>
///
/// Storage is Redis with TTL ≈ max access-token lifetime so entries
/// self-prune. The token signing key is unchanged — revocation is
/// out-of-band state checked on every request.
/// </summary>
public interface IJwtRevocationStore
{
    /// <summary>
    /// Mark a session id revoked. The entry lives as long as the longest access token
    /// (plus validation clock skew), so it outlives every token the session could have minted.
    /// </summary>
    Task RevokeSessionAsync(Guid sessionId, string reason, CancellationToken cancellationToken = default);

    /// <summary>True if the session id has been revoked and the entry has not expired.</summary>
    Task<bool> IsSessionRevokedAsync(Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Set the per-user "tokens issued at or before this cutoff are invalid" marker. Any
    /// existing or future access token whose <c>iat</c> &lt;= <paramref name="cutoffUtc"/>
    /// will be rejected by the auth middleware until the cutoff entry expires.
    /// </summary>
    Task RevokeAllForUserAsync(string aspNetUserId, DateTime cutoffUtc, string reason, CancellationToken cancellationToken = default);

    /// <summary>Returns the current revocation cutoff for the user, or null if none.</summary>
    Task<DateTime?> GetUserRevocationCutoffAsync(string aspNetUserId, CancellationToken cancellationToken = default);
}
