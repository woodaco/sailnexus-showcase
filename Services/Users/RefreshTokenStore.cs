using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <summary>
/// W2-2: hashed refresh-token store with rotation-with-reuse-detection.
/// Generates CSPRNG-random raw tokens (32 bytes base64url-encoded) and
/// persists only the SHA-256 of each. Token lookup hashes the presented
/// value and queries by hash; reuse of a consumed token triggers full
/// family revocation. Uses execution-strategy + transaction so the
/// consume+issue pair is atomic under EF retries.
/// </summary>
public sealed class RefreshTokenStore : IRefreshTokenStore
{
    private const int TokenByteLength = 32;
    private const string RevokeReason_ReuseDetected = "reuse_detected_family_revoked";

    private readonly IdentityContext _context;
    private readonly ILogger<RefreshTokenStore> _logger;

    public RefreshTokenStore(IdentityContext context, ILogger<RefreshTokenStore> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<IssuedRefreshToken> IssueAsync(
        string aspNetUserId,
        TimeSpan ttl,
        Guid? familyId = null,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(aspNetUserId);
        if (ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl));

        var raw = GenerateRawToken();
        var expiresAt = DateTime.UtcNow.Add(ttl);
        var record = new RefreshTokenRecord
        {
            TokenHash = HashToken(raw),
            AspNetUserId = aspNetUserId,
            FamilyId = familyId ?? Guid.NewGuid(),
            IssuedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt,
            CreatedIpAddress = ipAddress,
        };

        _context.RefreshTokenRecords.Add(record);
        await _context.SaveChangesAsync(cancellationToken);

        return new IssuedRefreshToken(raw, record.FamilyId, expiresAt);
    }

    public async Task<RefreshRotationResult> RotateAsync(
        string presentedRawToken,
        TimeSpan ttl,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(presentedRawToken))
        {
            return new RefreshRotationResult(RefreshRotationStatus.Unknown, null, null);
        }

        var hash = HashToken(presentedRawToken);

        // EF execution strategy + transaction for atomic consume+issue
        // under SQL Server's retry-on-transient-failure semantics.
        var strategy = _context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _context.Database.BeginTransactionAsync(cancellationToken);

            var existing = await _context.RefreshTokenRecords
                .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken);

            if (existing == null)
            {
                return new RefreshRotationResult(RefreshRotationStatus.Unknown, null, null);
            }

            // Reuse detection: a consumed token presented again means the
            // attacker (or a buggy client) is replaying. Nuke the whole
            // chain so neither the legitimate user nor the attacker can
            // keep refreshing.
            if (existing.ConsumedAt != null)
            {
                _logger.LogWarning(
                    "Refresh token reuse detected: family {FamilyId} for user {UserId} — revoking entire family",
                    existing.FamilyId, existing.AspNetUserId);

                var revoked = await _context.RefreshTokenRecords
                    .Where(r => r.FamilyId == existing.FamilyId
                             && r.RevokedAt == null)
                    .ToListAsync(cancellationToken);
                foreach (var r in revoked)
                {
                    r.RevokedAt = DateTime.UtcNow;
                    r.RevokedReason = RevokeReason_ReuseDetected;
                }
                await _context.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return new RefreshRotationResult(
                    RefreshRotationStatus.ReuseDetected, null, existing.AspNetUserId);
            }

            if (existing.RevokedAt != null)
            {
                return new RefreshRotationResult(
                    RefreshRotationStatus.Revoked, null, existing.AspNetUserId);
            }

            if (existing.ExpiresAt <= DateTime.UtcNow)
            {
                return new RefreshRotationResult(
                    RefreshRotationStatus.Expired, null, existing.AspNetUserId);
            }

            // Issue the replacement inside the same transaction so a
            // crash between consume and issue can't strand the user.
            var newRaw = GenerateRawToken();
            var newRecord = new RefreshTokenRecord
            {
                TokenHash = HashToken(newRaw),
                AspNetUserId = existing.AspNetUserId,
                FamilyId = existing.FamilyId,
                IssuedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.Add(ttl),
                CreatedIpAddress = ipAddress,
            };
            _context.RefreshTokenRecords.Add(newRecord);
            await _context.SaveChangesAsync(cancellationToken);

            existing.ConsumedAt = DateTime.UtcNow;
            existing.ReplacedById = newRecord.Id;
            await _context.SaveChangesAsync(cancellationToken);

            await tx.CommitAsync(cancellationToken);

            return new RefreshRotationResult(
                RefreshRotationStatus.Rotated,
                new IssuedRefreshToken(newRaw, newRecord.FamilyId, newRecord.ExpiresAt),
                existing.AspNetUserId);
        });
    }

    public async Task RevokeAsync(string presentedRawToken, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(presentedRawToken)) return;
        var hash = HashToken(presentedRawToken);
        var existing = await _context.RefreshTokenRecords
            .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken);
        if (existing == null || existing.RevokedAt != null) return;

        existing.RevokedAt = DateTime.UtcNow;
        existing.RevokedReason = reason;
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> RevokeAllForUserAsync(string aspNetUserId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId)) return 0;
        return await RevokeWhereAsync(
            r => r.AspNetUserId == aspNetUserId && r.RevokedAt == null && r.ConsumedAt == null,
            reason, cancellationToken);
    }

    public async Task<int> RevokeFamilyAsync(Guid familyId, string reason, CancellationToken cancellationToken = default)
    {
        return await RevokeWhereAsync(r => r.FamilyId == familyId && r.RevokedAt == null, reason, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetActiveFamilyIdsAsync(string aspNetUserId, DateTime? issuedAtOrBeforeUtc = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId)) return Array.Empty<Guid>();
        var now = DateTime.UtcNow;
        var query = _context.RefreshTokenRecords
            .Where(r => r.AspNetUserId == aspNetUserId && r.RevokedAt == null && r.ConsumedAt == null && r.ExpiresAt > now);
        if (issuedAtOrBeforeUtc is { } cutoff)
        {
            query = query.Where(r => r.IssuedAt <= cutoff);
        }
        return await query
            .Select(r => r.FamilyId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// One-statement revoke on a relational provider. The EF in-memory provider
    /// (integration tests) cannot translate ExecuteUpdate, so it takes the tracked
    /// path instead — same split as DealQualityMonitorJob.
    /// </summary>
    private async Task<int> RevokeWhereAsync(
        System.Linq.Expressions.Expression<Func<RefreshTokenRecord, bool>> predicate,
        string reason,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var query = _context.RefreshTokenRecords.Where(predicate);
        if (_context.Database.IsInMemory())
        {
            var rows = await query.ToListAsync(cancellationToken);
            foreach (var r in rows)
            {
                r.RevokedAt = now;
                r.RevokedReason = reason;
            }
            await _context.SaveChangesAsync(cancellationToken);
            return rows.Count;
        }
        return await query.ExecuteUpdateAsync(setters => setters
            .SetProperty(r => r.RevokedAt, now)
            .SetProperty(r => r.RevokedReason, reason), cancellationToken);
    }

    private static string GenerateRawToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(TokenByteLength);
        // base64url so the value is URL-safe + cookie-safe.
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static string HashToken(string raw)
    {
        var bytes = Encoding.UTF8.GetBytes(raw);
        var hash = SHA256.HashData(bytes);
        var sb = new StringBuilder(64);
        foreach (var b in hash) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }
}
