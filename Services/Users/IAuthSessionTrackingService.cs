namespace SailNexus.Services.Users;

/// <summary>
/// Active-session / device-management bookkeeping (T-0132) shared between
/// the auth controllers. A <c>UserSessions</c> row is one sign-in on one
/// device: <see cref="IAuthTokenIssuer"/> creates it with the sign-in's
/// refresh-token family, refresh touches it, and the <c>sn_session_id</c>
/// cookie lets the <c>/api/auth/sessions</c> listing mark the caller's own
/// row as "current".
///
/// <para>S18: the row's <c>RefreshTokenFamilyId</c> is also the <c>sid</c>
/// claim of every access token the session mints, so the revoke methods here
/// end a session for real: the refresh family is revoked (refresh fails) and
/// the sid is revoked (every access token of the session is 401), not just
/// the row's <c>IsActive</c> flag.</para>
/// </summary>
public interface IAuthSessionTrackingService
{
    /// <summary>Cookie name holding the current session id as a GUID string.</summary>
    string SessionCookieName { get; }

    /// <summary>
    /// Create a new <c>UserSession</c> row for <paramref name="userId"/> linked to the
    /// sign-in's refresh-token family, capturing the current request's UA + IP, write
    /// the <c>sn_session_id</c> cookie, and return the new row id.
    /// </summary>
    Task<Guid> CaptureSessionAsync(string userId, Guid refreshTokenFamilyId, CancellationToken ct = default);

    /// <summary>
    /// After a refresh rotation: bump <c>LastActivity</c> (and IP) on the row linked to
    /// <paramref name="refreshTokenFamilyId"/>. A family with no row (a sign-in from
    /// before S18) gets one, so the device shows up in the list and can be revoked.
    /// </summary>
    Task TouchOrCaptureSessionAsync(string userId, Guid refreshTokenFamilyId, CancellationToken ct = default);

    /// <summary>Read the current request's <c>sn_session_id</c> cookie, if any.</summary>
    Guid? TryReadCurrentSessionId();

    /// <summary>
    /// Logout: end the session <paramref name="sessionId"/> (the caller's <c>sid</c>):
    /// revoke its refresh family and its sid, and mark its row inactive. Other sessions
    /// of the user are untouched.
    /// </summary>
    Task EndSessionAsync(string userId, Guid sessionId, string reason, CancellationToken ct = default);

    /// <summary>
    /// Revoke the session row <paramref name="sessionRowId"/> if <paramref name="userId"/>
    /// owns it: its refresh family, its sid and its row. Another user's row (or an
    /// unknown id) is <see cref="SessionRevokeOutcome.NotFound"/> and is not touched.
    /// </summary>
    Task<SessionRevokeOutcome> RevokeSessionAsync(string userId, Guid sessionRowId, string reason, CancellationToken ct = default);

    /// <summary>
    /// Sign-out-others: revoke every session of <paramref name="userId"/> except the caller's
    /// (matched by <paramref name="currentSessionId"/>, the caller's sid, or else by
    /// <paramref name="currentRowId"/>, the session cookie). Each revoked session loses its
    /// row, its refresh family and its sid, so access tokens it mints LATER than the caller's
    /// die too (S19 / FIND-079). When the caller's session is known, live refresh families with
    /// no row are revoked as well. Access tokens minted before S18 carry no sid, so a per-user
    /// cutoff one second before <paramref name="callerIssuedAtUtc"/> (the caller's own iat) also
    /// ends them; it cannot reach the caller's current or later tokens. When the caller's session
    /// is unknown (a sid-less caller without a linked row), only refresh families whose live
    /// token is older than that cutoff are swept. Returns the number revoked.
    /// </summary>
    Task<int> RevokeOtherSessionsAsync(string userId, Guid? currentSessionId, Guid? currentRowId, DateTime? callerIssuedAtUtc, string reason, CancellationToken ct = default);

    /// <summary>
    /// S19: revoke every session of <paramref name="userId"/>, the caller's included: every
    /// active row and every live refresh family, each with its sid. Change-password uses it and
    /// then starts the caller a new session. Returns the number revoked.
    /// </summary>
    Task<int> RevokeAllSessionsAsync(string userId, string reason, CancellationToken ct = default);

    /// <summary>
    /// Derive a short, human-friendly device/browser label from the User-Agent
    /// header. Pure substring matching — no external dependency. Public so the
    /// sessions controller can apply the same fallback when <c>UserSession.DeviceInfo</c>
    /// is empty.
    /// </summary>
    string DeriveDeviceLabel(string? userAgent);
}

/// <summary>Result of <see cref="IAuthSessionTrackingService.RevokeSessionAsync"/>.</summary>
public enum SessionRevokeOutcome
{
    /// <summary>No row with that id belongs to the caller.</summary>
    NotFound,
    /// <summary>The row was already inactive; its family and sid were revoked again (idempotent).</summary>
    AlreadyRevoked,
    /// <summary>The row was active and is now revoked.</summary>
    Revoked,
}
