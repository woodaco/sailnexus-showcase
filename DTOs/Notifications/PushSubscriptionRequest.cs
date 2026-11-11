using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Wire shape the browser sends after <c>PushManager.subscribe()</c>. Mirrors
/// the <c>PushSubscription.toJSON()</c> output: an endpoint URL plus an inner
/// <c>keys</c> object containing the p256dh public key and auth secret (both
/// base64url-encoded, per RFC 8291).
/// </summary>
public class PushSubscriptionRequest
{
    [Required, MaxLength(500)]
    public string Endpoint { get; set; } = "";

    [Required]
    public PushSubscriptionKeys Keys { get; set; } = new();
}

public class PushSubscriptionKeys
{
    [Required, MaxLength(200)]
    public string P256dh { get; set; } = "";

    [Required, MaxLength(200)]
    public string Auth { get; set; } = "";
}
