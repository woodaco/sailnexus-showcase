using System;

namespace SailNexus.DTOs.Notifications;

public class VapidPublicKeyResponse
{
    public string PublicKey { get; set; } = "";

    /// <summary>False when push is disabled or keys haven't been generated — the frontend uses this to hide the subscribe toggle.</summary>
    public bool Enabled { get; set; }
}

public class VapidKeyPair
{
    public string PublicKey { get; set; } = "";
    public string PrivateKey { get; set; } = "";
    public string Subject { get; set; } = "";
    public bool Enabled { get; set; }
    public DateTime? GeneratedAt { get; set; }
}

/// <summary>
/// Admin-facing view of the VAPID configuration. The private signing key is
/// server-only — it is NEVER serialized to the client (it would be trivially
/// readable from the DOM via DevTools / XSS / a shared screen). Callers see
/// only whether a private key is configured.
/// </summary>
public class VapidKeyStatus
{
    public string PublicKey { get; set; } = "";
    public string Subject { get; set; } = "";
    public bool Enabled { get; set; }
    public DateTime? GeneratedAt { get; set; }
    public bool HasPrivateKey { get; set; }
}

public class PushSubscriptionResponse
{
    public int Id { get; set; }
    public string Endpoint { get; set; } = "";
    public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public bool IsActive { get; set; }
}
