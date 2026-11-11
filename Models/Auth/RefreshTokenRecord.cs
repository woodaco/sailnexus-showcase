using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Auth;

/// <summary>
/// W2-2: hashed refresh-token record with family + reuse detection.
///
/// Replaces the prior plaintext <c>ApplicationUser.RefreshToken</c> column
/// (a single string, no hashing, no rotation, no family). The old design
/// allowed presenting an already-rotated refresh token to bypass session
/// rotation; this design hashes every stored token, marks rotation
/// explicitly via <see cref="ConsumedAt"/> + <see cref="ReplacedById"/>,
/// and revokes the whole family on reuse — the canonical OAuth 2.0
/// "refresh-token rotation with reuse detection" pattern.
///
/// Lives in IdentityContext (refresh tokens are auth-side state).
/// </summary>
public class RefreshTokenRecord
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// SHA-256(base64url(rawToken)) — hex-encoded, 64 chars. The raw
    /// token is returned to the caller exactly once; we never persist it.
    /// </summary>
    [Required]
    [MaxLength(64)]
    public required string TokenHash { get; set; }

    /// <summary>
    /// ASP.NET Identity user id (string PK). Indexed for revoke-all-for-user.
    /// </summary>
    [Required]
    [MaxLength(450)]
    public required string AspNetUserId { get; set; }

    /// <summary>
    /// Family id — every token in a rotation chain shares the same Guid.
    /// On reuse detection (token presented twice) we revoke every record
    /// with this FamilyId, killing the whole chain.
    /// </summary>
    [Required]
    public Guid FamilyId { get; set; }

    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Set when this token is rotated (presented to /refresh-token and
    /// successfully exchanged for a new token). Subsequent presentation
    /// of the same token triggers family revocation.
    /// </summary>
    public DateTime? ConsumedAt { get; set; }

    /// <summary>
    /// Id of the <see cref="RefreshTokenRecord"/> that replaced this one
    /// during rotation. Populated atomically with <see cref="ConsumedAt"/>.
    /// </summary>
    public int? ReplacedById { get; set; }

    /// <summary>
    /// Set when the row is explicitly revoked (logout, family revoke,
    /// admin reset). Revoked tokens cannot be rotated even if not yet
    /// consumed or expired.
    /// </summary>
    public DateTime? RevokedAt { get; set; }

    [MaxLength(100)]
    public string? RevokedReason { get; set; }

    [MaxLength(45)]
    public string? CreatedIpAddress { get; set; }

    public bool IsActive => ConsumedAt is null && RevokedAt is null && ExpiresAt > DateTime.UtcNow;
}
