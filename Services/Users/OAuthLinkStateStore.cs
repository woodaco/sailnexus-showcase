using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using SailNexus.Infrastructure;

namespace SailNexus.Services.Users;

/// <summary>
/// S13 / FIND-069: Redis-backed <see cref="IOAuthLinkStateStore"/>.
/// <list type="bullet">
///   <item>Keys are SHA-256 of the nonce, so the cache never holds a
///   redeemable secret.</item>
///   <item>Values are data-protected (purpose
///   <c>SailNexus.OAuthLinkState.v1</c>) and carry the nonce hash, so a value
///   copied to another key, or edited in Redis, fails to redeem.</item>
///   <item>Single use is decided by an atomic <c>INCR</c> on a claim key: only
///   the caller that sees 1 may redeem. A Redis failure returns 0 and fails
///   closed.</item>
/// </list>
/// </summary>
public sealed class OAuthLinkStateStore : IOAuthLinkStateStore
{
    private const string StateKeyPrefix = "oauth:link:state:";
    private const string ClaimKeyPrefix = "oauth:link:claim:";
    private const string ProtectorPurpose = "SailNexus.OAuthLinkState.v1";
    private const int SecretByteLength = 32;

    private readonly ICacheService _cache;
    private readonly IDataProtector _protector;
    private readonly TimeProvider _clock;
    private readonly ILogger<OAuthLinkStateStore> _logger;

    public OAuthLinkStateStore(
        ICacheService cache,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<OAuthLinkStateStore> logger,
        TimeProvider? clock = null)
    {
        _cache = cache;
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
        _logger = logger;
        _clock = clock ?? TimeProvider.System;
    }

    public TimeSpan Lifetime { get; } = TimeSpan.FromMinutes(10);

    public async Task<OAuthLinkStateTicket> IssueAsync(string aspNetUserId, string provider, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(aspNetUserId);
        ArgumentException.ThrowIfNullOrEmpty(provider);

        var nonce = NewSecret();
        var binding = NewSecret();
        var nonceHash = Hash(nonce);
        var payload = new StoredState(
            NonceHash: nonceHash,
            UserId: aspNetUserId,
            Provider: provider,
            BindingHash: Hash(binding),
            IssuedAtUnixSeconds: _clock.GetUtcNow().ToUnixTimeSeconds());

        var protectedPayload = _protector.Protect(JsonSerializer.Serialize(payload));
        await _cache.SetAsync(StateKeyPrefix + nonceHash, protectedPayload, Lifetime, cancellationToken);

        _logger.LogInformation("OAuth link state minted (provider={Provider}, user={UserId}, ttl={Ttl})",
            provider, aspNetUserId, Lifetime);
        return new OAuthLinkStateTicket(nonce, binding);
    }

    public async Task<OAuthLinkState?> ConsumeAsync(string? nonce, string provider, string? browserBinding, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(nonce))
        {
            _logger.LogWarning("OAuth link callback without a link state (provider={Provider})", provider);
            return null;
        }

        var nonceHash = Hash(nonce);
        var stateKey = StateKeyPrefix + nonceHash;
        var protectedPayload = await _cache.GetAsync<string>(stateKey, cancellationToken);
        if (string.IsNullOrEmpty(protectedPayload))
        {
            _logger.LogWarning("OAuth link state unknown, expired or already used (provider={Provider})", provider);
            return null;
        }

        // Exactly one redeemer: INCR is atomic, so of any concurrent callers only one sees 1.
        var claim = await _cache.IncrementAsync(ClaimKeyPrefix + nonceHash, 1, Lifetime, cancellationToken);
        await _cache.RemoveAsync(stateKey, cancellationToken);
        if (claim != 1)
        {
            _logger.LogWarning("OAuth link state replayed (provider={Provider}, claim={Claim})", provider, claim);
            return null;
        }

        StoredState? state;
        try
        {
            state = JsonSerializer.Deserialize<StoredState>(_protector.Unprotect(protectedPayload));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            _logger.LogWarning(ex, "OAuth link state failed to unprotect (provider={Provider})", provider);
            return null;
        }

        if (state is null || !FixedTimeEquals(state.NonceHash, nonceHash))
        {
            _logger.LogWarning("OAuth link state does not belong to the presented nonce (provider={Provider})", provider);
            return null;
        }
        if (!string.Equals(state.Provider, provider, StringComparison.Ordinal))
        {
            _logger.LogWarning("OAuth link state minted for {Minted} presented to {Provider} callback", state.Provider, provider);
            return null;
        }
        if (string.IsNullOrEmpty(browserBinding) || !FixedTimeEquals(state.BindingHash, Hash(browserBinding)))
        {
            _logger.LogWarning("OAuth link state presented from a browser that did not start the link (provider={Provider}, user={UserId})",
                provider, state.UserId);
            return null;
        }

        var issuedAt = DateTimeOffset.FromUnixTimeSeconds(state.IssuedAtUnixSeconds);
        if (_clock.GetUtcNow() - issuedAt > Lifetime)
        {
            _logger.LogWarning("OAuth link state expired (provider={Provider}, user={UserId})", provider, state.UserId);
            return null;
        }

        return new OAuthLinkState(state.UserId, state.Provider, issuedAt);
    }

    private static string NewSecret() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretByteLength))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

    private sealed record StoredState(
        string NonceHash,
        string UserId,
        string Provider,
        string BindingHash,
        long IssuedAtUnixSeconds);
}
