using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Security;

/// <summary>
/// Persisted record of a revoked JWT/refresh token.
/// Used to ensure token revocations survive application restarts.
/// The in-memory cache serves as a fast-path lookup in front of this table.
/// </summary>
[Table("RevokedTokens")]
public class RevokedToken
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// SHA-256 hash of the token (never store raw tokens).
    /// </summary>
    [Required]
    [MaxLength(128)]
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>
    /// The user who owned this token, if known. Nullable for tokens
    /// where user context is not available.
    /// </summary>
    [MaxLength(450)]
    public string? UserId { get; set; }

    /// <summary>
    /// When the token was revoked.
    /// </summary>
    public DateTime RevokedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When the token naturally expires. Used for cleanup of old entries.
    /// </summary>
    public DateTime ExpiresAt { get; set; }
}
