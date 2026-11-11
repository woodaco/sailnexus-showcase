using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts;

/// <summary>
/// Implementation of <see cref="IPreferenceResolver"/>. Pure function — no I/O,
/// no side effects. Unit-tested in isolation with table-driven scenarios.
/// </summary>
public sealed class PreferenceResolver : IPreferenceResolver
{
    /// <summary>9 AM in the user's local timezone — sensible default delivery hour
    /// for daily/weekly digest emails when the user hasn't picked one.</summary>
    private const byte DefaultDigestHour = 9;

    public ResolvedChannelSet Resolve(
        NotificationPreferences prefs,
        AlertSubscription subscription,
        NotificationSeverity severity,
        DateTime eventTimeUtc)
    {
        // Deserialize the three hierarchy levels. Missing/malformed JSON is
        // treated as "inherit everything from the next level up".
        var globalBlock = CriteriaSerializer.DeserializePreferenceBlock(prefs.GlobalJson) ?? new PreferenceBlock();
        var perKindMap = CriteriaSerializer.DeserializePerKindPreferences(prefs.PerKindJson);
        PreferenceBlock? kindBlock = null;
        if (perKindMap is not null && perKindMap.TryGetValue(subscription.Kind, out var k))
            kindBlock = k;
        var subBlock = CriteriaSerializer.DeserializePreferenceBlock(subscription.PreferencesOverrideJson);

        // Deep-merge global → kind → sub
        var merged = Merge(globalBlock, kindBlock, subBlock);

        // Severity floor — if the merged minSeverity is above the event
        // severity, drop everything.
        var minSeverity = merged.MinSeverity ?? NotificationSeverity.Info;
        if ((byte)severity < (byte)minSeverity)
            return ResolvedChannelSet.AllSuppressed;

        // Pull channel settings with sensible defaults.
        var channels = merged.Channels ?? new ChannelsBlock();
        var inboxOn = channels.Inbox?.Enabled ?? true; // inbox is the floor — always on by default
        var emailOn = channels.Email?.Enabled ?? true;
        var pushOn = channels.Push?.Enabled ?? true;
        var smsEnabled = channels.Sms?.Enabled ?? false;
        var smsUrgentOnly = channels.Sms?.UrgentOnly ?? true;
        var smsOn = smsEnabled && (!smsUrgentOnly || severity == NotificationSeverity.Urgent);

        var emailFrequency = channels.Email?.DigestMode ?? DigestFrequency.Instant;
        var pushFrequency = channels.Push?.DigestMode ?? DigestFrequency.Instant;
        var emailDigestHour = channels.Email?.DigestHour ?? DefaultDigestHour;

        // SMS is per-event by contract — Twilio digest doesn't make sense for
        // 140-char messages. Force Instant regardless of merged preference so
        // a stray UI toggle can't surprise users with a daily SMS digest.
        // (Tracked in dispatcher: SMS deliveries are never batched into a
        // DigestBatch row.)

        // Quiet hours — urgent events bypass; others are either suppressed
        // or held for batch delivery at the end of quiet hours.
        var respectQuiet = merged.RespectQuietHours ?? true;
        var isQuiet = respectQuiet && IsWithinQuietHours(prefs, eventTimeUtc);
        var bypassQuiet = severity == NotificationSeverity.Urgent;
        var suppressedByQuiet = false;
        var holdForQuiet = false;
        DateTime? holdUntil = null;

        if (isQuiet && !bypassQuiet)
        {
            if (prefs.QuietHoursBehavior == QuietHoursBehavior.Suppress)
            {
                // Drop email/push/sms; leave inbox on (users check inbox when they wake up).
                emailOn = false;
                pushOn = false;
                smsOn = false;
                suppressedByQuiet = true;
            }
            else
            {
                // HoldAndBatch — dispatcher treats this as a pseudo-digest
                // that flushes when quiet hours end.
                holdForQuiet = true;
                holdUntil = ComputeQuietHoursEndUtc(prefs, eventTimeUtc);
            }
        }

        return new ResolvedChannelSet(
            Inbox: inboxOn,
            Email: emailOn,
            Push: pushOn,
            Sms: smsOn,
            EmailFrequency: emailFrequency,
            PushFrequency: pushFrequency,
            EmailDigestHour: emailDigestHour,
            SuppressedBySeverity: false,
            SuppressedByQuietHours: suppressedByQuiet,
            HoldForQuietHours: holdForQuiet,
            QuietHoursHoldUntilUtc: holdUntil,
            MaxPerDay: merged.MaxPerDay);
    }

    internal static PreferenceBlock Merge(PreferenceBlock global, PreferenceBlock? kind, PreferenceBlock? sub)
    {
        // Clone global as the base, then deep-merge kind + sub non-null fields.
        var result = CloneBlock(global);
        if (kind is not null) MergeInto(result, kind);
        if (sub is not null) MergeInto(result, sub);
        return result;
    }

    private static PreferenceBlock CloneBlock(PreferenceBlock src) => new()
    {
        Channels = src.Channels is null ? null : new ChannelsBlock
        {
            Inbox = src.Channels.Inbox is null ? null : new InboxChannelBlock { Enabled = src.Channels.Inbox.Enabled },
            Email = src.Channels.Email is null ? null : new EmailChannelBlock
            {
                Enabled = src.Channels.Email.Enabled,
                DigestMode = src.Channels.Email.DigestMode,
                DigestHour = src.Channels.Email.DigestHour
            },
            Push = src.Channels.Push is null ? null : new PushChannelBlock
            {
                Enabled = src.Channels.Push.Enabled,
                DigestMode = src.Channels.Push.DigestMode
            },
            Sms = src.Channels.Sms is null ? null : new SmsChannelBlock
            {
                Enabled = src.Channels.Sms.Enabled,
                UrgentOnly = src.Channels.Sms.UrgentOnly
            }
        },
        MinSeverity = src.MinSeverity,
        MaxPerDay = src.MaxPerDay,
        RespectQuietHours = src.RespectQuietHours
    };

    private static void MergeInto(PreferenceBlock target, PreferenceBlock overlay)
    {
        if (overlay.MinSeverity.HasValue) target.MinSeverity = overlay.MinSeverity;
        if (overlay.MaxPerDay.HasValue) target.MaxPerDay = overlay.MaxPerDay;
        if (overlay.RespectQuietHours.HasValue) target.RespectQuietHours = overlay.RespectQuietHours;

        if (overlay.Channels is null) return;
        target.Channels ??= new ChannelsBlock();

        if (overlay.Channels.Inbox is not null)
        {
            target.Channels.Inbox ??= new InboxChannelBlock();
            if (overlay.Channels.Inbox.Enabled.HasValue) target.Channels.Inbox.Enabled = overlay.Channels.Inbox.Enabled;
        }
        if (overlay.Channels.Email is not null)
        {
            target.Channels.Email ??= new EmailChannelBlock();
            if (overlay.Channels.Email.Enabled.HasValue) target.Channels.Email.Enabled = overlay.Channels.Email.Enabled;
            if (overlay.Channels.Email.DigestMode.HasValue) target.Channels.Email.DigestMode = overlay.Channels.Email.DigestMode;
            if (overlay.Channels.Email.DigestHour.HasValue) target.Channels.Email.DigestHour = overlay.Channels.Email.DigestHour;
        }
        if (overlay.Channels.Push is not null)
        {
            target.Channels.Push ??= new PushChannelBlock();
            if (overlay.Channels.Push.Enabled.HasValue) target.Channels.Push.Enabled = overlay.Channels.Push.Enabled;
            if (overlay.Channels.Push.DigestMode.HasValue) target.Channels.Push.DigestMode = overlay.Channels.Push.DigestMode;
        }
        if (overlay.Channels.Sms is not null)
        {
            target.Channels.Sms ??= new SmsChannelBlock();
            if (overlay.Channels.Sms.Enabled.HasValue) target.Channels.Sms.Enabled = overlay.Channels.Sms.Enabled;
            if (overlay.Channels.Sms.UrgentOnly.HasValue) target.Channels.Sms.UrgentOnly = overlay.Channels.Sms.UrgentOnly;
        }
    }

    internal static bool IsWithinQuietHours(NotificationPreferences prefs, DateTime eventTimeUtc)
    {
        if (!prefs.QuietHoursStart.HasValue || !prefs.QuietHoursEnd.HasValue) return false;

        var tz = ResolveTimeZoneOrUtc(prefs.TimeZone);
        var localTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(eventTimeUtc, DateTimeKind.Utc), tz);
        var localTod = localTime.TimeOfDay;
        var start = prefs.QuietHoursStart.Value;
        var end = prefs.QuietHoursEnd.Value;

        // Two cases: same-day window (start < end) or midnight-spanning window.
        if (start < end)
            return localTod >= start && localTod < end;

        // e.g., 22:00 → 07:00 spans midnight
        return localTod >= start || localTod < end;
    }

    private static DateTime ComputeQuietHoursEndUtc(NotificationPreferences prefs, DateTime eventTimeUtc)
    {
        if (!prefs.QuietHoursEnd.HasValue) return eventTimeUtc;

        var tz = ResolveTimeZoneOrUtc(prefs.TimeZone);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(eventTimeUtc, DateTimeKind.Utc), tz);
        var localEndToday = localNow.Date + prefs.QuietHoursEnd.Value;

        // If the end time already passed today (midnight-spanning case
        // where we're in the early-morning portion), use today's end.
        // Otherwise, use tomorrow's end.
        if (localNow.TimeOfDay >= prefs.QuietHoursEnd.Value
            && prefs.QuietHoursStart.HasValue
            && localNow.TimeOfDay >= prefs.QuietHoursStart.Value)
        {
            localEndToday = localEndToday.AddDays(1);
        }

        return TimeZoneInfo.ConvertTimeToUtc(localEndToday, tz);
    }

    private static TimeZoneInfo ResolveTimeZoneOrUtc(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }
}
