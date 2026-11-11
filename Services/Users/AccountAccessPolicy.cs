using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SailNexus.Data;
using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <summary>
/// S20 / FIND-080: the one answer to "may this account be signed in?". The
/// <see cref="ApplicationUser"/> row is the single truth — <c>IsActive</c>,
/// <c>IsDeleted</c> and the Identity lockout. The domain <c>User.IsActive</c>
/// is only a mirror kept for display and never decides access.
///
/// <para>Every way into a session asks it: password login, OAuth sign-in (both
/// through <see cref="ISignInPolicy"/>), MFA completion, dev-session, refresh,
/// and <c>OnTokenValidated</c> on every authenticated request. Public share
/// links ask it about their owner.</para>
/// </summary>
public interface IAccountAccessPolicy
{
    /// <summary>
    /// Decide for an already-loaded user. A null user (not found, or hidden by
    /// the soft-delete query filter) is <see cref="AccountAccess.Deleted"/>.
    /// </summary>
    Task<AccountAccess> CanSignInAsync(ApplicationUser? user, AccountAccessPurpose purpose, CancellationToken cancellationToken = default);

    /// <summary>
    /// Decide by id. The account state is cached for 60 seconds per process —
    /// this is the per-request check in <c>OnTokenValidated</c> — and dropped by
    /// <see cref="Invalidate"/> whenever this process changes it. Another
    /// instance can serve a stale "active" for at most the cache lifetime;
    /// <see cref="RevokeAccessAsync"/> also revokes every session (shared in
    /// Redis), which cuts the user off everywhere at once.
    /// </summary>
    Task<AccountAccess> CanSignInAsync(string aspNetUserId, AccountAccessPurpose purpose, CancellationToken cancellationToken = default);

    /// <summary>Drop the cached state of one user (after any change to it).</summary>
    void Invalidate(string aspNetUserId);

    /// <summary>
    /// The account was disabled, locked or deleted: drop the cached state and
    /// end every session of the user — each row, refresh family and <c>sid</c>
    /// (S18), plus a per-user cutoff for <c>sid</c>-less pre-S18 access tokens —
    /// so nothing minted before stays usable even if the account is re-enabled.
    /// </summary>
    Task RevokeAccessAsync(string aspNetUserId, string reason, CancellationToken cancellationToken = default);
}

public enum AccountAccess
{
    Allowed,

    /// <summary><c>IsActive</c> is false (self-deactivated, admin disable or admin lock).</summary>
    Disabled,

    /// <summary>Soft-deleted, or no such user.</summary>
    Deleted,

    /// <summary>Identity lockout in force (failed attempts, or an admin lock). Blocks new sessions only.</summary>
    LockedOut,
}

public enum AccountAccessPurpose
{
    /// <summary>Starting a session: password, OAuth, MFA completion, dev-session. Lockout applies.</summary>
    NewSession,

    /// <summary>
    /// Keeping one: refresh, every authenticated request, a share link's owner.
    /// A failed-attempt lockout does NOT end live sessions — otherwise anyone
    /// guessing passwords could sign the owner out. An admin lock also sets
    /// <c>IsActive = false</c>, so it does end them.
    /// </summary>
    ContinueSession,
}

public sealed class AccountAccessPolicy : IAccountAccessPolicy
{
    public static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(60);

    private readonly IdentityContext _identityContext;
    private readonly IMemoryCache _cache;
    private readonly IAuthSessionTrackingService _sessionTracking;
    private readonly IJwtRevocationStore _jwtRevocationStore;
    private readonly ILogger<AccountAccessPolicy> _logger;

    public AccountAccessPolicy(
        IdentityContext identityContext,
        IMemoryCache cache,
        IAuthSessionTrackingService sessionTracking,
        IJwtRevocationStore jwtRevocationStore,
        ILogger<AccountAccessPolicy> logger)
    {
        _identityContext = identityContext;
        _cache = cache;
        _sessionTracking = sessionTracking;
        _jwtRevocationStore = jwtRevocationStore;
        _logger = logger;
    }

    /// <summary>The account state this policy reads, nothing else.</summary>
    public sealed record AccountState(bool IsActive, bool IsDeleted, bool LockoutEnabled, DateTimeOffset? LockoutEnd);

    /// <summary>The rule itself, pure.</summary>
    public static AccountAccess Evaluate(AccountState? state, AccountAccessPurpose purpose, DateTimeOffset now)
    {
        if (state is null || state.IsDeleted) return AccountAccess.Deleted;
        if (!state.IsActive) return AccountAccess.Disabled;
        if (purpose == AccountAccessPurpose.NewSession
            && state.LockoutEnabled
            && state.LockoutEnd is { } end
            && end > now)
        {
            return AccountAccess.LockedOut;
        }
        return AccountAccess.Allowed;
    }

    public static AccountState? StateOf(ApplicationUser? user) =>
        user is null ? null : new AccountState(user.IsActive, user.IsDeleted, user.LockoutEnabled, user.LockoutEnd);

    public Task<AccountAccess> CanSignInAsync(ApplicationUser? user, AccountAccessPurpose purpose, CancellationToken cancellationToken = default) =>
        Task.FromResult(Evaluate(StateOf(user), purpose, DateTimeOffset.UtcNow));

    public async Task<AccountAccess> CanSignInAsync(string aspNetUserId, AccountAccessPurpose purpose, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId)) return AccountAccess.Deleted;

        var key = CacheKey(aspNetUserId);
        if (!_cache.TryGetValue(key, out CachedState? cached) || cached is null)
        {
            // IgnoreQueryFilters: a soft-deleted row must read as Deleted, not as "no row".
            var state = await _identityContext.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => u.Id == aspNetUserId)
                .Select(u => new AccountState(u.IsActive, u.IsDeleted, u.LockoutEnabled, u.LockoutEnd))
                .FirstOrDefaultAsync(cancellationToken);
            cached = new CachedState(state);
            _cache.Set(key, cached, CacheLifetime);
        }

        return Evaluate(cached.State, purpose, DateTimeOffset.UtcNow);
    }

    public void Invalidate(string aspNetUserId)
    {
        if (!string.IsNullOrEmpty(aspNetUserId))
        {
            _cache.Remove(CacheKey(aspNetUserId));
        }
    }

    public async Task RevokeAccessAsync(string aspNetUserId, string reason, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(aspNetUserId);

        Invalidate(aspNetUserId);
        var revoked = await _sessionTracking.RevokeAllSessionsAsync(aspNetUserId, reason, cancellationToken);
        // Pre-S18 access tokens carry no sid; only the per-user cutoff reaches them.
        // It sits one second before the current one (iat is whole seconds): every
        // sid-less token is far older, and a session started right after a
        // re-enable in this same second must not die with the old ones (as S19).
        var nowSecond = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        await _jwtRevocationStore.RevokeAllForUserAsync(aspNetUserId, nowSecond.AddSeconds(-1).UtcDateTime, reason, cancellationToken);

        _logger.LogInformation(
            "Account access revoked for user {UserId} ({Reason}); sessions ended: {Count}",
            aspNetUserId, reason, revoked);
    }

    private static string CacheKey(string aspNetUserId) => $"account-access:{aspNetUserId}";

    /// <summary>Wrapper so a missing user (null state) is cached too.</summary>
    private sealed record CachedState(AccountState? State);
}

/// <summary>S20: thrown by <see cref="IAuthTokenIssuer"/> when asked to mint a session for an account that may not have one.</summary>
public sealed class AccountAccessDeniedException : InvalidOperationException
{
    public AccountAccessDeniedException(string aspNetUserId, AccountAccess access)
        : base($"No session may be issued for user {aspNetUserId}: account {access}.")
    {
        AspNetUserId = aspNetUserId;
        Access = access;
    }

    public string AspNetUserId { get; }

    public AccountAccess Access { get; }
}
