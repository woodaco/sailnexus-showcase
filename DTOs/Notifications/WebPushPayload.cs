namespace SailNexus.DTOs.Notifications;

/// <summary>
/// The JSON payload serialized into an encrypted Web Push message. The
/// browser service worker receives this as <c>event.data.json()</c> inside
/// its <c>push</c> listener and maps it into <c>showNotification</c> options.
/// </summary>
public class WebPushPayload
{
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";

    /// <summary>Click-through URL opened by the service worker on notification click.</summary>
    public string? Url { get; set; }

    /// <summary>Icon URL (PNG/SVG). Falls back to /favicon.png in the SW.</summary>
    public string? Icon { get; set; }

    /// <summary>
    /// Notification tag — notifications sharing a tag replace each other in
    /// the OS tray (per W3C Notifications spec). Use to collapse repeats.
    /// </summary>
    public string? Tag { get; set; }
}
