namespace SailNexus.Services.Users;

/// <summary>
/// W2-7: one-time authorization-code exchange for OAuth callbacks.
///
/// Before this existed, the OAuth callback ended by 302-redirecting the
/// browser to <c>/auth/oauth/callback#access_token=…&amp;refresh_token=…</c>.
/// Fragments are kept out of HTTP logs and referer headers, but they
/// still:
/// <list type="bullet">
///   <item>Land in browser history (back-button leaks the token).</item>
///   <item>Are visible to every browser extension on the page.</item>
///   <item>Are vulnerable to fragment-fixation if the callback page has
///         any unsafe script-src.</item>
/// </list>
///
/// Code-exchange model: the callback issues an opaque CSPRNG code (32
/// random bytes, base64url), stores the freshly-minted access+refresh
/// tokens against that code in Redis with a 60s TTL, and redirects with
/// <c>#code=&lt;opaque&gt;</c>. The SPA then POSTs the code (plus its
/// CSRF token if applicable) to <c>/api/auth/oauth/exchange</c> and the
/// server returns the tokens in the JSON body. The code is one-time —
/// exchanging it deletes the entry; replays return 404.
/// </summary>
public interface IOAuthAuthorizationCodeStore
{
    /// <summary>
    /// Mint a one-time code, store the given payload against it, return the
    /// raw code to the caller. The raw code is the only artifact carrying
    /// the tokens forward in the URL fragment.
    /// </summary>
    Task<string> IssueAsync(OAuthExchangePayload payload, TimeSpan ttl, CancellationToken cancellationToken = default);

    /// <summary>
    /// Look up and delete the payload behind a code. Returns null if the
    /// code is unknown, expired, or has already been consumed.
    /// </summary>
    Task<OAuthExchangePayload?> ConsumeAsync(string code, CancellationToken cancellationToken = default);
}

/// <summary>
/// Payload stored against a one-time OAuth code. Carries only what the
/// SPA's exchange call needs to mint a session — never bearer claims
/// beyond the issued JWT pair. S14: when <see cref="RequiresMfa"/> is set
/// the JWT pair is absent and <see cref="MfaToken"/> carries the limited
/// MFA-pending token instead.
/// </summary>
public sealed record OAuthExchangePayload(
    string? AccessToken,
    string? RefreshToken,
    string Provider,
    string ReturnTo,
    string AspNetUserId,
    bool IsNewUser,
    bool IsNewLink,
    bool RequiresMfa = false,
    string? MfaToken = null,
    string? Email = null);
