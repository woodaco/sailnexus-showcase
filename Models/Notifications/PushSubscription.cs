using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Notifications;

/// <summary>
/// Browser Web Push (VAPID / RFC 8030) subscription for a single user+browser.
/// One row per (UserId, Endpoint). Distinct from <see cref="UserDeviceEntity"/>,
/// which represents FCM/APNs native-device tokens — the two push stacks coexist
/// and this row always represents a W3C Push API subscription with elliptic-curve
/// keys (p256dh) and auth secret negotiated in the browser.
/// </summary>
public class PushSubscription
{
    public int Id { get; set; }

    /// <summary>Business user id (SailboatNexusContext.Users.Id).</summary>
    public int UserId { get; set; }

    /// <summary>Full push-service endpoint URL (e.g. https://fcm.googleapis.com/fcm/send/...).</summary>
    [Required]
    [MaxLength(500)]
    public string Endpoint { get; set; } = "";

    /// <summary>Client-side P-256 ECDH public key, base64url-encoded (~87 chars).</summary>
    [Required]
    [MaxLength(200)]
    public string P256dh { get; set; } = "";

    /// <summary>Client-side auth secret, base64url-encoded (~22 chars).</summary>
    [Required]
    [MaxLength(200)]
    public string Auth { get; set; } = "";

    /// <summary>Best-effort UA string captured at subscription time, for display only.</summary>
    [MaxLength(200)]
    public string? UserAgent { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Flipped to false when the push endpoint returns 404/410 or the user
    /// unsubscribes from settings.
    /// </summary>
    public bool IsActive { get; set; } = true;

    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }
}
