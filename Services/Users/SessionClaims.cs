using System.Security.Claims;

namespace SailNexus.Services.Users;

/// <summary>
/// S18: the <c>sid</c> claim every session access token carries. Its value is
/// the session's refresh-token family id, so one id names a sign-in on one
/// device across every refresh: the refresh tokens of the family, the access
/// tokens minted from them, and the <c>UserSessions</c> row that lists it.
/// </summary>
public static class SessionClaims
{
    /// <summary>JWT claim name (RFC 7519 registry / OpenID Connect session id).</summary>
    public const string SessionId = "sid";

    /// <summary>
    /// Reads the session id from a validated principal. The bearer handler may
    /// map the short <c>sid</c> name to <see cref="ClaimTypes.Sid"/>, so both
    /// spellings are accepted. Null for a token minted before S18 or for a
    /// value that is not a GUID.
    /// </summary>
    public static Guid? GetSessionId(ClaimsPrincipal? principal)
    {
        var raw = principal?.FindFirst(SessionId)?.Value ?? principal?.FindFirst(ClaimTypes.Sid)?.Value;
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    /// <summary>
    /// S19: the token's <c>iat</c> (issued-at, unix seconds) as UTC, or null when absent or
    /// malformed. Every access token JwtTokenService mints carries one.
    /// </summary>
    public static DateTime? GetIssuedAtUtc(ClaimsPrincipal? principal)
    {
        var raw = principal?.FindFirst("iat")?.Value;
        return long.TryParse(raw, out var unix) ? DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime : null;
    }
}
