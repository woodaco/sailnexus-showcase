using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts.Channels;

/// <summary>
/// Per-user per-dispatch config built by <see cref="ChannelConfigResolver"/>
/// and passed to every <see cref="INotificationChannelAdapter"/> invocation.
/// Caches all the values an adapter needs to make a send decision without
/// going back to the database.
/// </summary>
public sealed record ResolvedChannelConfig(
    int UserId,
    string? AspNetUserId,
    string? EmailAddress,
    string? PhoneE164,
    IReadOnlyList<UserDeviceEntity> Devices,
    TimeZoneInfo TimeZone,
    TimeSpan? QuietHoursStart,
    TimeSpan? QuietHoursEnd,
    bool SmsOptIn,
    bool SmsVerified);
