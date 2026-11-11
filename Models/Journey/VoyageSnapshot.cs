using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Journey;

/// <summary>
/// Immutable point-in-time capture of a user's voyage, accessible via a
/// signed public URL. Used for sharing: "here's my sailboat-buying journey."
/// Payload is a JSON blob (see <see cref="DTOs.Journey.VoyageSnapshotPayload"/>)
/// so the shape can evolve without migrations.
/// </summary>
public class VoyageSnapshot
{
    public int Id { get; set; }

    /// <summary>
    /// Opaque 48-char hex token used in the public URL. Generated server-side
    /// by <see cref="System.Security.Cryptography.RandomNumberGenerator.GetBytes(int)"/>
    /// (24 bytes → 48 hex chars). Tokens are not HMAC-signed: the server holds
    /// the database row and rejects unknown tokens, so the unguessable
    /// 192-bit secret IS the authorization. Rotating a token is a hard delete
    /// — see <see cref="DTOs.Journey.VoyageShareResponse"/>.
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string Token { get; set; } = string.Empty;

    /// <summary>Owning user (AspNetUserId). The snapshot is public, so this
    /// is only used for audit and "my snapshots" listings.</summary>
    [Required]
    [MaxLength(450)]
    public string AspNetUserId { get; set; } = string.Empty;

    /// <summary>The user-visible display name captured at snapshot time. Optional
    /// — user can opt to share without a name.</summary>
    [MaxLength(200)]
    public string? DisplayName { get; set; }

    /// <summary>When the snapshot was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Public-access expiration. Defaults to 90 days from creation.</summary>
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(90);

    /// <summary>Count of times the public URL has been loaded. Increments on each GET.</summary>
    public int ViewCount { get; set; }

    /// <summary>Serialized JSON payload — see <see cref="DTOs.Journey.VoyageSnapshotPayload"/>.</summary>
    [Required]
    public string PayloadJson { get; set; } = "{}";
}
