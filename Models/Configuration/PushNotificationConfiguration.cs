using System;

namespace SailNexus.Models.Configuration;

/// <summary>
/// Single-row server-side Web Push (VAPID / RFC 8292) configuration. Holds
/// the VAPID key-pair and admin contact subject used on every push send.
///
/// Keys are generated via <c>WebPush.VapidHelper.GenerateVapidKeys()</c> once
/// (admin-triggered) and persisted here — never in appsettings, never in
/// source. <see cref="Enabled"/> is a safety switch that skips push sends
/// without deleting the key-pair, for outage / maintenance windows.
/// </summary>
public class PushNotificationConfiguration
{
    public int Id { get; set; }

    /// <summary>Base64url-encoded P-256 public key. Exposed to browsers via /api/push/public-key.</summary>
    public string? VapidPublicKey { get; set; }

    /// <summary>Base64url-encoded P-256 private key. Server-only; never leaves the backend.</summary>
    public string? VapidPrivateKey { get; set; }

    /// <summary>
    /// VAPID "sub" claim — an mailto:/https: URI the push service can use to
    /// contact the application operator per RFC 8292 §2.1.
    /// </summary>
    public string VapidSubject { get; set; } = "mailto:admin@sailnexus.local";

    /// <summary>When false, <see cref="Services.Notifications.IWebPushService.SendAsync"/> returns a skip.</summary>
    public bool Enabled { get; set; }

    public DateTime? GeneratedAt { get; set; }

    public static PushNotificationConfiguration CreateDefault() => new()
    {
        VapidPublicKey = null,
        VapidPrivateKey = null,
        VapidSubject = "mailto:admin@sailnexus.local",
        Enabled = false,
        GeneratedAt = null
    };
}
