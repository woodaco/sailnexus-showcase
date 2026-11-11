using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <summary>
/// W2-11: single source of truth for minting an access + refresh token pair
/// for an authenticated user. Every successful auth path — password login,
/// trusted-device shortcut, MFA validation, OAuth callback, dev-session
/// helper — funnels through here.
///
/// Why this exists: before W2-11 the six mint sites each duplicated the
/// same three-step incantation:
/// <code>
///   var roles  = await userManager.GetRolesAsync(user);
///   var jwt    = await jwtTokenService.GenerateAccessTokenAsync(user, roles, rememberMe);
///   var ttl    = ResolveRefreshTokenTtl(rememberMe);
///   var issued = await refreshTokenStore.IssueAsync(user.Id, ttl, ipAddress);
/// </code>
/// Five-of-six computed TTL slightly differently; one forgot ipAddress;
/// one used the wrong refresh-token TTL when rememberMe was true. A
/// single issuer makes "issue a session" one call and one place to fix.
/// </summary>
public interface IAuthTokenIssuer
{
    /// <summary>
    /// Mint an access + refresh token pair for an already-authenticated user.
    /// Caller has verified credentials; this just packages the result.
    /// S18: each call starts a new session — a new refresh family whose id is
    /// the access token's <c>sid</c> claim, and a <c>UserSessions</c> row
    /// (plus the <c>sn_session_id</c> cookie) linked to it.
    /// </summary>
    Task<IssuedSessionTokens> IssueAsync(IssueAuthTokenRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Inputs for <see cref="IAuthTokenIssuer.IssueAsync"/>.
/// </summary>
public sealed class IssueAuthTokenRequest
{
    /// <summary>The authenticated identity user.</summary>
    public required ApplicationUser User { get; init; }

    /// <summary>
    /// True extends both access-token and refresh-token TTLs to the
    /// configured "remember me" lifetimes. Defaults false.
    /// </summary>
    public bool RememberMe { get; init; }

    /// <summary>
    /// Optional IP address to persist on the refresh-token row (audit /
    /// forensics; refresh tokens carry the IP that minted them).
    /// </summary>
    public string? IpAddress { get; init; }
}

/// <summary>
/// Output of a successful mint. The raw refresh token is returned exactly
/// once — only the SHA-256 hash is persisted server-side.
/// </summary>
public sealed record IssuedSessionTokens(
    string AccessToken,
    string RawRefreshToken,
    DateTime RefreshTokenExpiresAt,
    IReadOnlyList<string> Roles,
    Guid SessionId);
