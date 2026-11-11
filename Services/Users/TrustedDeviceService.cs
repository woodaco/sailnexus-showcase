using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Users;
using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <summary>
/// EF-backed implementation of <see cref="ITrustedDeviceService"/>.
/// Storage is in <see cref="IdentityContext"/>; raw cookie tokens are
/// hashed with SHA-256 before persistence so a database leak does not
/// allow cookie replay.
/// </summary>
public sealed class TrustedDeviceService : ITrustedDeviceService
{
    private const int TokenByteLength = 32; // 256 bits of entropy
    private readonly IdentityContext _db;
    private readonly ILogger<TrustedDeviceService> _logger;

    public TrustedDeviceService(IdentityContext db, ILogger<TrustedDeviceService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<string> RegisterAsync(
        string userId,
        string? userAgent,
        string? ipAddress,
        TimeSpan ttl,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("userId required", nameof(userId));
        if (ttl <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(ttl), "ttl must be positive");

        var raw = GenerateRawToken();
        var hash = HashToken(raw);
        var now = DateTime.UtcNow;

        _db.TrustedDevices.Add(new TrustedDevice
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DeviceTokenHash = hash,
            UserAgent = Truncate(userAgent, 512),
            IpAddressFirstSeen = Truncate(ipAddress, 64),
            CreatedAt = now,
            LastUsedAt = now,
            ExpiresAt = now.Add(ttl),
            RevokedAt = null,
        });
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Registered trusted device for user {UserId} (TTL {TtlDays}d)",
            userId, ttl.TotalDays);
        return raw;
    }

    public async Task<bool> IsTrustedAsync(string userId, string rawToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(rawToken))
            return false;
        var hash = HashToken(rawToken);
        var now = DateTime.UtcNow;

        var device = await _db.TrustedDevices
            .FirstOrDefaultAsync(d =>
                d.DeviceTokenHash == hash
                && d.UserId == userId
                && d.RevokedAt == null
                && d.ExpiresAt > now,
                ct);

        if (device is null)
            return false;

        device.LastUsedAt = now;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<TrustedDeviceDto>> ListAsync(string userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        return await _db.TrustedDevices
            .Where(d => d.UserId == userId && d.RevokedAt == null && d.ExpiresAt > now)
            .OrderByDescending(d => d.LastUsedAt)
            .Select(d => new TrustedDeviceDto
            {
                Id = d.Id,
                UserAgent = d.UserAgent,
                CreatedAt = d.CreatedAt,
                LastUsedAt = d.LastUsedAt,
                ExpiresAt = d.ExpiresAt,
            })
            .ToListAsync(ct);
    }

    public async Task<bool> RevokeAsync(string userId, Guid deviceId, CancellationToken ct = default)
    {
        var device = await _db.TrustedDevices
            .FirstOrDefaultAsync(d => d.Id == deviceId && d.UserId == userId, ct);
        if (device is null) return false;
        if (device.RevokedAt is not null) return true; // already revoked, idempotent
        device.RevokedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Revoked trusted device {DeviceId} for user {UserId}", deviceId, userId);
        return true;
    }

    public async Task<int> RevokeAllAsync(string userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var devices = await _db.TrustedDevices
            .Where(d => d.UserId == userId && d.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var d in devices) d.RevokedAt = now;
        if (devices.Count > 0) await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Revoked {Count} trusted devices for user {UserId}", devices.Count, userId);
        return devices.Count;
    }

    // ── crypto ──────────────────────────────────────────────────────────

    private static string GenerateRawToken()
    {
        Span<byte> bytes = stackalloc byte[TokenByteLength];
        RandomNumberGenerator.Fill(bytes);
        return Base64UrlEncode(bytes);
    }

    /// <summary>
    /// SHA-256 of the raw token, encoded base64url. Same algorithm
    /// the recovery-code path uses elsewhere — chosen for parity, and
    /// because trust cookies are bearer credentials with limited
    /// scope (skip the MFA prompt), not password-equivalent secrets.
    /// </summary>
    internal static string HashToken(string rawToken)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(rawToken), hash);
        return Base64UrlEncode(hash);
    }

    private static string Base64UrlEncode(ReadOnlySpan<byte> bytes)
    {
        var b64 = Convert.ToBase64String(bytes);
        return b64.Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return value.Length <= max ? value : value.Substring(0, max);
    }
}
