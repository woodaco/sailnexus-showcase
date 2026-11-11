namespace SailNexus.Models.Notifications;

/// <summary>
/// How often non-instant deliveries are rolled up. <see cref="Instant"/> means
/// the delivery is NOT digested (picked up immediately by the dispatcher).
/// <see cref="QuietHoursHold"/> is a pseudo-frequency applied when a delivery
/// falls inside the user's quiet hours and severity is below Urgent — the
/// delivery gets held until the quiet hours end.
/// </summary>
public enum DigestFrequency : byte
{
    Instant = 0,
    Hourly = 1,
    Daily = 2,
    Weekly = 3,
    QuietHoursHold = 10
}
