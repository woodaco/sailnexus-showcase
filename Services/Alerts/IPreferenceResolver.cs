using SailNexus.Models.Alerts;
using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts;

/// <summary>
/// Pure function that resolves the effective notification preferences for a
/// single user + subscription + event, applying the 3-level hierarchy
/// (global → per-Kind → per-Subscription override) plus severity filter +
/// quiet hours.
///
/// Deliberately a separate interface so it can be unit-tested in isolation
/// without spinning up the matcher or DB. Lives in plan Section 1.5.
/// </summary>
public interface IPreferenceResolver
{
    ResolvedChannelSet Resolve(
        NotificationPreferences prefs,
        AlertSubscription subscription,
        NotificationSeverity severity,
        DateTime eventTimeUtc);
}

/// <summary>
/// Output of the 3-level preference resolution. Consumed by the dispatcher to
/// decide which <see cref="NotificationDelivery"/> rows to create and whether
/// any of them should be suppressed or held for quiet-hours batching.
/// </summary>
public sealed record ResolvedChannelSet(
    bool Inbox,
    bool Email,
    bool Push,
    bool Sms,
    DigestFrequency EmailFrequency,
    DigestFrequency PushFrequency,
    byte EmailDigestHour,
    bool SuppressedBySeverity,
    bool SuppressedByQuietHours,
    bool HoldForQuietHours,
    DateTime? QuietHoursHoldUntilUtc,
    int? MaxPerDay)
{
    public static ResolvedChannelSet AllSuppressed { get; } =
        new(false, false, false, false, DigestFrequency.Instant, DigestFrequency.Instant, 9, true, false, false, null, null);

    public bool AnyChannelEnabled => Inbox || Email || Push || Sms;
}
