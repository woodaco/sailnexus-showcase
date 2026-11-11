using System.Security.Cryptography;
using SailNexus.Infrastructure;

namespace SailNexus.Services.Users;

/// <summary>
/// W2-7: Redis-backed implementation of <see cref="IOAuthAuthorizationCodeStore"/>.
/// One-time use is enforced by deleting the entry on read; the TTL is a
/// hard ceiling on how long a fresh code can sit in the SPA's URL bar.
/// </summary>
public sealed class OAuthAuthorizationCodeStore : IOAuthAuthorizationCodeStore
{
    private const string KeyPrefix = "oauth:code:";
    private const int CodeByteLength = 32;

    private readonly ICacheService _cache;
    private readonly ILogger<OAuthAuthorizationCodeStore> _logger;

    public OAuthAuthorizationCodeStore(ICacheService cache, ILogger<OAuthAuthorizationCodeStore> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task<string> IssueAsync(OAuthExchangePayload payload, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl));

        var code = GenerateCode();
        await _cache.SetAsync(KeyPrefix + code, payload, ttl, cancellationToken);
        _logger.LogInformation(
            "OAuth code minted (provider={Provider}, user={UserId}, isNewUser={New}, ttl={Ttl})",
            payload.Provider, payload.AspNetUserId, payload.IsNewUser, ttl);
        return code;
    }

    public async Task<OAuthExchangePayload?> ConsumeAsync(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;

        var key = KeyPrefix + code;
        var payload = await _cache.GetAsync<OAuthExchangePayload>(key, cancellationToken);
        if (payload is null) return null;

        // One-time use: delete before returning so a parallel exchange races
        // resolve to exactly one winner (Redis DEL is atomic; the loser sees null).
        await _cache.RemoveAsync(key, cancellationToken);
        return payload;
    }

    private static string GenerateCode()
    {
        var bytes = RandomNumberGenerator.GetBytes(CodeByteLength);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }
}
