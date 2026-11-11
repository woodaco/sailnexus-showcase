using System.Collections.Generic;

namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Aggregate outcome of a <see cref="Services.Notifications.IWebPushService.SendAsync"/>
/// call: per-subscription counts plus structured per-failure detail. Marked
/// "skipped" by the caller when the whole request is short-circuited (push
/// disabled, no active subscriptions).
/// </summary>
public class WebPushSendResult
{
    public int SentCount { get; set; }
    public int FailedCount { get; set; }
    public int DisabledCount { get; set; }
    public bool Skipped { get; set; }
    public string? SkipReason { get; set; }
    public List<WebPushSendDetail> Details { get; set; } = new();

    public static WebPushSendResult Skip(string reason) =>
        new() { Skipped = true, SkipReason = reason };
}

public class WebPushSendDetail
{
    public int SubscriptionId { get; set; }
    public string Endpoint { get; set; } = "";
    public bool Success { get; set; }

    /// <summary>HTTP status from the push service (201 on success, 404/410 on gone, etc.).</summary>
    public int? StatusCode { get; set; }
    public string? Error { get; set; }

    /// <summary>True when the endpoint was flipped to inactive due to 404/410.</summary>
    public bool Disabled { get; set; }
}
