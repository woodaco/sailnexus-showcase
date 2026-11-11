using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Auth;

/// <summary>
/// A device the user has marked as "remembered" during MFA. Holds the
/// SHA-256 hash of an opaque cookie token (never the raw token itself)
/// so that compromising the database does not let an attacker replay
/// trusted-device cookies. Lookups are by hash.
///
/// Lifetime: created on successful MFA validation when the user opted
/// into "Remember this device". Default TTL is 30 days. Revocation is
/// soft (sets <see cref="RevokedAt"/>) so we keep an audit trail of
/// which devices were trusted and when access was withdrawn.
///
/// Lives in <c>IdentityContext</c> alongside the rest of the
/// auth/identity material — boat-domain code never touches it.
/// </summary>
public class TrustedDevice
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// FK to <see cref="ApplicationUser.Id"/>. Identity user-IDs are
    /// nvarchar(450) by default, but in practice we issue GUIDs, so 64
    /// is enough — we still cap at 450 to remain compatible with any
    /// legacy non-GUID Ids that might exist in production.
    /// </summary>
    [Required]
    [MaxLength(450)]
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// SHA-256 hash (Base64 URL-safe encoding) of the random
    /// cookie token. The raw token is stored only in the user's
    /// browser cookie — we hash on every lookup and compare. Indexed
    /// unique so cookie validation is a single point lookup.
    /// </summary>
    [Required]
    [MaxLength(128)]
    public string DeviceTokenHash { get; set; } = string.Empty;

    /// <summary>
    /// User-agent header captured at registration time. Surfaced in
    /// the trusted-devices management UI so users can identify the
    /// device they're revoking.
    /// </summary>
    [MaxLength(512)]
    public string? UserAgent { get; set; }

    /// <summary>
    /// IP address observed when the cookie was first issued. Stored
    /// for forensics only — not used in the trust decision (mobile
    /// users roam between networks; locking trust to an IP would be
    /// hostile UX).
    /// </summary>
    [MaxLength(64)]
    public string? IpAddressFirstSeen { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Absolute expiry. Cookies past this point are treated as
    /// untrusted regardless of revocation state.
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Bumped on every successful trust-cookie validation. Powers the
    /// "Last used" column in the management UI.
    /// </summary>
    public DateTime LastUsedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Soft-revocation marker. Non-null means the user (or admin)
    /// explicitly withdrew trust from this device.
    /// </summary>
    public DateTime? RevokedAt { get; set; }
}
