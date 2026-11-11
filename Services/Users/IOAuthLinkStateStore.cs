namespace SailNexus.Services.Users;

/// <summary>
/// S13 / FIND-069: server-side, single-use state for the OAuth account-link
/// round trip.
///
/// <c>link-challenge</c> runs for an authenticated caller and mints a state
/// that records <c>{userId, provider}</c>. Two secrets leave the server:
/// <list type="bullet">
///   <item>the <b>nonce</b>, carried in <c>AuthenticationProperties.Items</c>
///   (inside the provider handler's data-protected <c>state</c>, validated
///   against its correlation cookie) — never in the URL;</item>
///   <item>the <b>browser binding</b>, an HttpOnly cookie scoped to
///   <c>/api/auth/oauth</c>, so a state minted in A's browser is useless in
///   B's even if the nonce leaks.</item>
/// </list>
/// <c>link-callback</c> takes its target account only from
/// <see cref="ConsumeAsync"/>; a query-string <c>userId</c> is never read.
/// The state is consumed exactly once — every presentation burns it, success
/// or not — and expires after <see cref="Lifetime"/>.
/// </summary>
public interface IOAuthLinkStateStore
{
    /// <summary>How long a minted state stays redeemable.</summary>
    TimeSpan Lifetime { get; }

    /// <summary>Mint a state for <paramref name="aspNetUserId"/> linking <paramref name="provider"/>.</summary>
    Task<OAuthLinkStateTicket> IssueAsync(string aspNetUserId, string provider, CancellationToken cancellationToken = default);

    /// <summary>
    /// Redeem the state behind <paramref name="nonce"/>. Returns null when the
    /// nonce is unknown, expired or already used, when it was minted for a
    /// different provider, or when <paramref name="browserBinding"/> is not the
    /// binding minted with it. The state is spent by this call either way.
    /// </summary>
    Task<OAuthLinkState?> ConsumeAsync(string? nonce, string provider, string? browserBinding, CancellationToken cancellationToken = default);
}

/// <summary>The two secrets a fresh link state hands to the challenge.</summary>
public sealed record OAuthLinkStateTicket(string Nonce, string BrowserBinding);

/// <summary>
/// A consumed link state. Only <see cref="OAuthLinkStateStore"/> constructs
/// one, so holding an instance proves the state was minted for this user by
/// <c>link-challenge</c> and redeemed exactly once.
/// </summary>
public sealed class OAuthLinkState
{
    internal OAuthLinkState(string aspNetUserId, string provider, DateTimeOffset issuedAt)
    {
        AspNetUserId = aspNetUserId;
        Provider = provider;
        IssuedAt = issuedAt;
    }

    public string AspNetUserId { get; }
    public string Provider { get; }
    public DateTimeOffset IssuedAt { get; }
}
