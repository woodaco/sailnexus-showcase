using Microsoft.Extensions.Options;
using SailNexus.Infrastructure;

namespace SailNexus.Services.Users;

/// <summary>
/// W2-3: Redis-backed JWT revocation store. See <see cref="IJwtRevocationStore"/>
/// for semantics. All entries carry a TTL ≈ the access-token lifetime so the
/// store self-prunes without a sweep job.
/// </summary>
public sealed class JwtRevocationStore : IJwtRevocationStore
{
    private const string SessionKeyPrefix = "jwt:revoked_sid:";
    private const string UserCutoffKeyPrefix = "jwt:user_cutoff:";

    // Floor for cutoff TTL — never write a cutoff entry with TTL < this even
    // if max access-token life is tiny, so the cutoff outlives any in-flight
    // access token that was already minted before the cutoff was set.
    private static readonly TimeSpan CutoffMinTtl = TimeSpan.FromHours(24);

    // Bearer validation tolerates this much clock skew (Program.cs
    // TokenValidationParameters.ClockSkew), so a token stays acceptable that
    // long past its exp. A revoked-session entry must outlive it.
    private static readonly TimeSpan ValidationClockSkew = TimeSpan.FromMinutes(1);

    private readonly ICacheService _cache;
    private readonly ILogger<JwtRevocationStore> _logger;
    private readonly TimeSpan _maxAccessTokenLifetime;

    public JwtRevocationStore(ICacheService cache, IOptions<JwtConfiguration> jwtConfig, ILogger<JwtRevocationStore> logger)
    {
        _cache = cache;
        _logger = logger;
        var cfg = jwtConfig.Value;
        // Take the larger of the two access-token lifetimes — rememberMe extends it.
        _maxAccessTokenLifetime = cfg.RememberMeAccessTokenExpiry > cfg.AccessTokenExpiry
            ? cfg.RememberMeAccessTokenExpiry
            : cfg.AccessTokenExpiry;
    }

    public async Task RevokeSessionAsync(Guid sessionId, string reason, CancellationToken cancellationToken = default)
    {
        if (sessionId == Guid.Empty) return;
        var ttl = _maxAccessTokenLifetime + ValidationClockSkew;

        await _cache.SetAsync(SessionKeyPrefix + sessionId.ToString("N"), reason, ttl, cancellationToken);
        _logger.LogInformation("JWT session revoked: {SessionId} (reason={Reason}, ttl={Ttl})", sessionId, reason, ttl);
    }

    public async Task<bool> IsSessionRevokedAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        if (sessionId == Guid.Empty) return false;
        return await _cache.ExistsAsync(SessionKeyPrefix + sessionId.ToString("N"), cancellationToken);
    }

    public async Task RevokeAllForUserAsync(string aspNetUserId, DateTime cutoffUtc, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId)) return;

        // Persist the unix-seconds cutoff so the middleware comparison is integer-cheap.
        var unix = new DateTimeOffset(cutoffUtc, TimeSpan.Zero).ToUnixTimeSeconds();
        var ttl = _maxAccessTokenLifetime;
        if (ttl < CutoffMinTtl) ttl = CutoffMinTtl;

        await _cache.SetAsync(UserCutoffKeyPrefix + aspNetUserId, unix, ttl, cancellationToken);
        _logger.LogInformation(
            "JWT user-cutoff set: user={UserId} cutoff={CutoffUnix} reason={Reason} ttl={Ttl}",
            aspNetUserId, unix, reason, ttl);
    }

    public async Task<DateTime?> GetUserRevocationCutoffAsync(string aspNetUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId)) return null;
        var unix = await _cache.GetAsync<long?>(UserCutoffKeyPrefix + aspNetUserId, cancellationToken);
        return unix is null or 0 ? null : DateTimeOffset.FromUnixTimeSeconds(unix.Value).UtcDateTime;
    }
}
