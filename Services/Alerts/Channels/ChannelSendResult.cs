namespace SailNexus.Services.Alerts.Channels;

/// <summary>
/// Outcome of a single channel send attempt. Returned by every
/// <see cref="INotificationChannelAdapter"/> implementation; the dispatcher
/// translates this into <see cref="Models.Notifications.NotificationDelivery"/>
/// state transitions.
/// </summary>
public sealed record ChannelSendResult(
    bool Success,
    string? ProviderMessageId,
    string? ErrorCode,     // "TRANSIENT" | "PERMANENT" | null on success
    string? ErrorMessage,
    string? SkipReason = null)   // populated on Skipped outcomes (Success=true, no error)
{
    public static ChannelSendResult Succeeded(string? providerMessageId = null) =>
        new(Success: true, ProviderMessageId: providerMessageId, ErrorCode: null, ErrorMessage: null);

    public static ChannelSendResult Skipped(string reason) =>
        new(Success: true, ProviderMessageId: null, ErrorCode: null, ErrorMessage: null, SkipReason: reason);

    public static ChannelSendResult TransientFailure(string message) =>
        new(Success: false, ProviderMessageId: null, ErrorCode: "TRANSIENT", ErrorMessage: message);

    public static ChannelSendResult PermanentFailure(string message) =>
        new(Success: false, ProviderMessageId: null, ErrorCode: "PERMANENT", ErrorMessage: message);

    /// <summary>Successful send without a provider message id (e.g., digests).</summary>
    public static ChannelSendResult SuccessWithNoProviderId =>
        new(Success: true, ProviderMessageId: null, ErrorCode: null, ErrorMessage: null);

    /// <summary>Digest-flush path where the batch had no events attached.</summary>
    public static ChannelSendResult SkippedEmpty =>
        new(Success: true, ProviderMessageId: null, ErrorCode: null, ErrorMessage: null, SkipReason: "empty_batch");
}
