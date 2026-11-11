using System;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Alerts;

/// <summary>
/// Table-driven [Theory] tests for <see cref="PreferenceResolver"/> covering:
/// severity floor, SMS gating, both quiet-hours behaviors, Urgent bypass,
/// midnight-spanning quiet-hour windows, and the 3-level merge hierarchy.
///
/// Defaults baked into the resolver: all four channels default ON, SMS defaults
/// to <c>UrgentOnly=true</c>, MinSeverity defaults to <c>Info</c>, digest mode
/// defaults to <c>Instant</c> (9am flush). The tests exercise those defaults
/// deliberately rather than re-configuring every channel.
///
/// Merge precedence (as implemented by <c>PreferenceResolver.Merge</c>): the
/// per-Kind block is applied last, so for a given field the effective
/// precedence is per-Kind &gt; per-Subscription &gt; global. Non-null values at a
/// higher level win; null values inherit from the level below.
/// </summary>
public class PreferenceResolverTests
{
    // ── helpers ──────────────────────────────────────────────────────────

    private static NotificationPreferences BasePrefs(
        string? globalJson = null,
        string? perKindJson = null,
        string timeZone = "UTC",
        QuietHoursBehavior? quietHoursBehavior = null,
        TimeSpan? quietHoursStart = null,
        TimeSpan? quietHoursEnd = null)
        => new()
        {
            GlobalJson = globalJson ?? "{}",
            PerKindJson = perKindJson ?? "{}",
            TimeZone = timeZone,
            QuietHoursStart = quietHoursStart,
            QuietHoursEnd = quietHoursEnd,
            QuietHoursBehavior = quietHoursBehavior ?? QuietHoursBehavior.Suppress,
        };

    private static AlertSubscription Sub(
        AlertSubscriptionKind kind = AlertSubscriptionKind.BoatWatch,
        string? preferencesOverrideJson = null)
        => new()
        {
            Kind = kind,
            PreferencesOverrideJson = preferencesOverrideJson,
        };

    private static readonly PreferenceResolver _sut = new();

    // xunit's Assert.Equal(bool, bool, string) is ambiguous (resolves to a
    // comparer/predicate overload), so route the labelled bool comparisons
    // through a single unambiguous helper.
    private static void AssertSame(bool expected, bool actual, string label)
        => Assert.True(expected == actual, label);

    private static DateTime UtcDate(int hour)
        => new(2025, 6, 15, hour, 0, 0, DateTimeKind.Utc);

    // A window inside which UtcDate(23) (23:00) sits and UtcDate(12) (12:00)
    // does not — the midnight-spanning 22:00 → 07:00 range.
    private static readonly TimeSpan _midnightStart = new(22, 0, 0);
    private static readonly TimeSpan _midnightEnd = new(7, 0, 0);

    // ── (1) Severity floor ──────────────────────────────────────────────

    [Theory]
    // min=Notable, event=Info → suppressed
    [InlineData(2, NotificationSeverity.Info)]
    // min=Urgent, event=Info → suppressed
    [InlineData(3, NotificationSeverity.Info)]
    // min=Urgent, event=Notable → suppressed
    [InlineData(3, NotificationSeverity.Notable)]
    public void Resolve_SeverityBelowMin_IsAllSuppressed(byte minByte, NotificationSeverity severity)
    {
        var min = (NotificationSeverity)minByte;
        var prefs = BasePrefs(
            globalJson: CriteriaSerializer.Serialize(new PreferenceBlock { MinSeverity = min }));
        var sub = Sub();

        var resolved = _sut.Resolve(prefs, sub, severity, UtcDate(12));

        Assert.True(resolved.SuppressedBySeverity);
        Assert.False(resolved.Inbox);
        Assert.False(resolved.Email);
        Assert.False(resolved.Push);
        Assert.False(resolved.Sms);
        Assert.False(resolved.AnyChannelEnabled);
    }

    [Theory]
    // min=Info, event=Info → passes
    [InlineData(1, NotificationSeverity.Info)]
    // min=Notable, event=Notable → passes
    [InlineData(2, NotificationSeverity.Notable)]
    // min=Notable, event=Urgent → passes
    [InlineData(2, NotificationSeverity.Urgent)]
    // min=Urgent, event=Urgent → passes
    [InlineData(3, NotificationSeverity.Urgent)]
    public void Resolve_SeverityAtOrAboveMin_IsNotSuppressed(byte minByte, NotificationSeverity severity)
    {
        var min = (NotificationSeverity)minByte;
        var prefs = BasePrefs(
            globalJson: CriteriaSerializer.Serialize(new PreferenceBlock { MinSeverity = min }));
        var sub = Sub();

        var resolved = _sut.Resolve(prefs, sub, severity, UtcDate(12));

        Assert.False(resolved.SuppressedBySeverity);
        Assert.True(resolved.AnyChannelEnabled);
    }

    // ── (2) SMS gating (UrgentOnly) ─────────────────────────────────────

    [Theory]
    // Notable + UrgentOnly=true → SMS off
    [InlineData(NotificationSeverity.Notable, true, false)]
    // Info + UrgentOnly=true → SMS off
    [InlineData(NotificationSeverity.Info, true, false)]
    // Urgent + UrgentOnly=true → SMS on
    [InlineData(NotificationSeverity.Urgent, true, true)]
    // Notable + UrgentOnly=false → SMS on
    [InlineData(NotificationSeverity.Notable, false, true)]
    // Info + UrgentOnly=false → SMS on
    [InlineData(NotificationSeverity.Info, false, true)]
    // Urgent + UrgentOnly=false → SMS on
    [InlineData(NotificationSeverity.Urgent, false, true)]
    public void Resolve_SmsGating_MatchesUrgentOnly(
        NotificationSeverity severity, bool urgentOnly, bool expectedSms)
    {
        var global = new PreferenceBlock
        {
            Channels = new ChannelsBlock
            {
                Sms = new SmsChannelBlock { Enabled = true, UrgentOnly = urgentOnly }
            }
        };
        var prefs = BasePrefs(globalJson: CriteriaSerializer.Serialize(global));
        var sub = Sub();

        var resolved = _sut.Resolve(prefs, sub, severity, UtcDate(12));

        Assert.Equal(expectedSms, resolved.Sms);
    }

    // ── (3) QuietHoursBehavior.Suppress ─────────────────────────────────

    [Theory]
    // Same-day 09:00–17:00 window, UTC. Notable event (non-Urgent → quiet hours apply).
    // Inside: email/push suppressed. Outside: email/push on. (SMS is off throughout
    // because the default SMS block is UrgentOnly and the event is Notable.)
    [InlineData(10, true, false, false)]  // 10:00 inside 09:00–17:00
    [InlineData(14, true, false, false)]  // 14:00 inside
    [InlineData(8, false, true, true)]    // 08:00 before 09:00
    [InlineData(18, false, true, true)]   // 18:00 after 17:00
    public void Resolve_SuppressBehavior_SuppressesEmailPushSmsDuringQuietHours(
        int utcHour, bool expectedQuiet, bool expectedEmail, bool expectedPush)
    {
        var prefs = BasePrefs(
            quietHoursBehavior: QuietHoursBehavior.Suppress,
            quietHoursStart: new TimeSpan(9, 0, 0),
            quietHoursEnd: new TimeSpan(17, 0, 0));
        var sub = Sub();
        var eventTimeUtc = UtcDate(utcHour);

        var resolved = _sut.Resolve(prefs, sub, NotificationSeverity.Notable, eventTimeUtc);

        Assert.True(resolved.Inbox);  // inbox is the always-on floor
        Assert.Equal(expectedEmail, resolved.Email);
        Assert.Equal(expectedPush, resolved.Push);
        Assert.False(resolved.Sms);   // Notable + default UrgentOnly SMS
        Assert.Equal(expectedQuiet, resolved.SuppressedByQuietHours);
    }

    // ── (4) QuietHoursBehavior.HoldAndBatch ─────────────────────────────

    [Theory]
    // 10:00 inside 09:00–17:00 → hold until 17:00 UTC
    [InlineData(10, true, 17)]
    // 08:00 outside → no hold
    [InlineData(8, false, 0)]
    public void Resolve_HoldAndBatchBehavior_SetsHoldFields(
        int utcHour, bool expectedHold, int holdHourUtc)
    {
        var prefs = BasePrefs(
            quietHoursBehavior: QuietHoursBehavior.HoldAndBatch,
            quietHoursStart: new TimeSpan(9, 0, 0),
            quietHoursEnd: new TimeSpan(17, 0, 0));
        var sub = Sub();
        var eventTimeUtc = UtcDate(utcHour);

        var resolved = _sut.Resolve(prefs, sub, NotificationSeverity.Notable, eventTimeUtc);

        Assert.Equal(expectedHold, resolved.HoldForQuietHours);
        if (expectedHold)
        {
            Assert.NotNull(resolved.QuietHoursHoldUntilUtc);
            Assert.Equal(UtcDate(holdHourUtc), resolved.QuietHoursHoldUntilUtc);
        }
        else
        {
            Assert.Null(resolved.QuietHoursHoldUntilUtc);
        }
    }

    // ── (5) Urgent bypasses quiet hours ─────────────────────────────────

    [Theory]
    [InlineData(QuietHoursBehavior.Suppress)]
    [InlineData(QuietHoursBehavior.HoldAndBatch)]
    public void Resolve_UrgentBypassesQuietHours_RegardlessOfBehavior(QuietHoursBehavior behavior)
    {
        // 23:00 is inside the midnight-spanning 22:00→07:00 window.
        var prefs = BasePrefs(
            quietHoursBehavior: behavior,
            quietHoursStart: _midnightStart,
            quietHoursEnd: _midnightEnd);
        var sub = Sub();
        var eventTimeUtc = UtcDate(23);

        var resolved = _sut.Resolve(prefs, sub, NotificationSeverity.Urgent, eventTimeUtc);

        Assert.False(resolved.SuppressedByQuietHours);
        Assert.False(resolved.HoldForQuietHours);
        Assert.Null(resolved.QuietHoursHoldUntilUtc);
        Assert.True(resolved.AnyChannelEnabled);
        Assert.True(resolved.Email);  // not suppressed
        Assert.True(resolved.Push);
    }

    // ── (6) Midnight-spanning quiet hours ───────────────────────────────

    [Theory]
    // 22:00→07:00 spans midnight. 23:00 is inside the "after-midnight" half.
    [InlineData(23, true, "23:00 UTC inside 22:00→07:00 (after-midnight half)")]
    // 03:00 is inside the "before-midnight" half.
    [InlineData(3, true, "03:00 UTC inside 22:00→07:00 (before-midnight half)")]
    // 22:00 is the inclusive start.
    [InlineData(22, true, "22:00 UTC at inclusive start of 22:00→07:00")]
    // 12:00 is in the gap.
    [InlineData(12, false, "12:00 UTC outside 22:00→07:00 (gap)")]
    // 21:00 is just before the start.
    [InlineData(21, false, "21:00 UTC outside 22:00→07:00 (before start)")]
    // 07:00 is the exclusive end.
    [InlineData(7, false, "07:00 UTC at exclusive end of 22:00→07:00")]
    public void Resolve_MidnightSpanningWindow_CorrectlyClassifies(
        int utcHour, bool expectedQuiet, string label)
    {
        var prefs = BasePrefs(
            quietHoursBehavior: QuietHoursBehavior.Suppress,
            quietHoursStart: _midnightStart,
            quietHoursEnd: _midnightEnd);
        var sub = Sub();
        var eventTimeUtc = UtcDate(utcHour);

        var resolved = _sut.Resolve(prefs, sub, NotificationSeverity.Notable, eventTimeUtc);

        AssertSame(expectedQuiet, PreferenceResolver.IsWithinQuietHours(prefs, eventTimeUtc), label);
        AssertSame(expectedQuiet, resolved.SuppressedByQuietHours, label);
        // Suppress mode: quiet → email/push off; not quiet → email/push on.
        AssertSame(!expectedQuiet, resolved.Email, label + ": email");
        AssertSame(!expectedQuiet, resolved.Push, label + ": push");
    }

    // ── (7) 3-level merge hierarchy ─────────────────────────────────────

    [Fact]
    public void Merge_SubscriptionOverride_WinsOverGlobal()
    {
        var global = new PreferenceBlock
        {
            Channels = new ChannelsBlock
            {
                Email = new EmailChannelBlock { Enabled = false, DigestMode = DigestFrequency.Daily }
            },
            MaxPerDay = 10,
        };
        var sub = new PreferenceBlock
        {
            Channels = new ChannelsBlock
            {
                Email = new EmailChannelBlock { Enabled = true }
            }
        };

        var merged = PreferenceResolver.Merge(global, null, sub);

        // Subscription re-enables email.
        Assert.True(merged.Channels!.Email!.Enabled);
        // DigestMode not set by subscription → inherits global Daily.
        Assert.Equal(DigestFrequency.Daily, merged.Channels.Email.DigestMode);
        // MaxPerDay not set by subscription → inherits global 10.
        Assert.Equal(10, merged.MaxPerDay);
    }

    [Fact]
    public void Merge_PerKindOverride_WinsOverGlobal()
    {
        var global = new PreferenceBlock
        {
            MinSeverity = NotificationSeverity.Urgent,
            MaxPerDay = 5,
        };
        var perKind = new PreferenceBlock
        {
            MinSeverity = NotificationSeverity.Notable
        };

        var merged = PreferenceResolver.Merge(global, perKind, null);

        // Per-Kind MinSeverity overrides global.
        Assert.Equal(NotificationSeverity.Notable, merged.MinSeverity);
        // MaxPerDay not set by per-Kind → inherits global 5.
        Assert.Equal(5, merged.MaxPerDay);
    }

    [Fact]
    public void Merge_AllThreeLevels_AppliedWithoutConflict()
    {
        var global = new PreferenceBlock
        {
            Channels = new ChannelsBlock
            {
                Email = new EmailChannelBlock { Enabled = false }
            },
            MaxPerDay = 10,
        };
        var perKind = new PreferenceBlock
        {
            Channels = new ChannelsBlock
            {
                Push = new PushChannelBlock { Enabled = true }
            }
        };
        var sub = new PreferenceBlock
        {
            Channels = new ChannelsBlock
            {
                Email = new EmailChannelBlock { Enabled = true }
            },
            MaxPerDay = 20,
        };

        var merged = PreferenceResolver.Merge(global, perKind, sub);

        // Email: subscription re-enables it (global had it off).
        Assert.True(merged.Channels!.Email!.Enabled);
        // Push: only per-Kind sets it → on.
        Assert.True(merged.Channels.Push!.Enabled);
        // MaxPerDay: subscription wins over global (20 over 10).
        Assert.Equal(20, merged.MaxPerDay);
    }

    [Fact]
    public void Merge_NullLevels_InheritFromAvailableLevels()
    {
        var global = new PreferenceBlock { MinSeverity = NotificationSeverity.Notable };

        // No per-Kind, no subscription → everything comes from global.
        var merged = PreferenceResolver.Merge(global, null, null);

        Assert.Equal(NotificationSeverity.Notable, merged.MinSeverity);
        Assert.Null(merged.MaxPerDay);  // global didn't set it
    }

    [Fact]
    public void Merge_EmptyGlobal_ReturnsEmptyMergedBlock()
    {
        // Merge clones global as the base and does NOT apply defaults (those are
        // applied in Resolve). An empty global with no overrides → null channels,
        // null scalars.
        var merged = PreferenceResolver.Merge(new PreferenceBlock(), null, null);

        Assert.Null(merged.Channels);
        Assert.Null(merged.MinSeverity);
        Assert.Null(merged.MaxPerDay);
    }

    // ── IsWithinQuietHours static tests ─────────────────────────────────

    [Theory]
    // No quiet hours configured → false
    [InlineData(-1, -1)]
    // Start set, end null → false
    [InlineData(9, -1)]
    // End set, start null → false
    [InlineData(-1, 17)]
    public void IsWithinQuietHours_NoOrPartialConfig_ReturnsFalse(int startHour, int endHour)
    {
        var prefs = new NotificationPreferences
        {
            TimeZone = "UTC",
            QuietHoursStart = startHour < 0 ? null : new TimeSpan(startHour, 0, 0),
            QuietHoursEnd = endHour < 0 ? null : new TimeSpan(endHour, 0, 0),
        };

        Assert.False(PreferenceResolver.IsWithinQuietHours(prefs, UtcDate(12)));
    }

    [Theory]
    // Same-day 09:00–17:00, UTC.
    [InlineData("UTC", 9, 17, 10, true, "09:00–17:00, 10:00 inside")]
    [InlineData("UTC", 9, 17, 8, false, "09:00–17:00, 08:00 before start")]
    [InlineData("UTC", 9, 17, 17, false, "09:00–17:00, 17:00 exclusive end")]
    [InlineData("UTC", 9, 17, 16, true, "09:00–17:00, 16:00 inside")]
    // Midnight-spanning 22:00→07:00, UTC.
    [InlineData("UTC", 22, 7, 23, true, "22:00→07:00, 23:00 inside")]
    [InlineData("UTC", 22, 7, 3, true, "22:00→07:00, 03:00 inside")]
    [InlineData("UTC", 22, 7, 12, false, "22:00→07:00, 12:00 gap")]
    [InlineData("UTC", 22, 7, 21, false, "22:00→07:00, 21:00 before start")]
    [InlineData("UTC", 22, 7, 7, false, "22:00→07:00, 07:00 exclusive end")]
    public void IsWithinQuietHours_Windows_ClassifiedCorrectly(
        string timeZone, int startHour, int endHour, int utcHour, bool expected, string label)
    {
        var eventTimeUtc = UtcDate(utcHour);
        var prefs = new NotificationPreferences
        {
            TimeZone = timeZone,
            QuietHoursStart = new TimeSpan(startHour, 0, 0),
            QuietHoursEnd = new TimeSpan(endHour, 0, 0),
        };

        AssertSame(expected, PreferenceResolver.IsWithinQuietHours(prefs, eventTimeUtc), label);
    }

    // ── End-to-end: severity + quiet-hours interaction ──────────────────
    //
    // SMS defaults to OFF (smsEnabled default false, line 46 of the resolver)
    // and is not auto-enabled by severity — UrgentOnly only gates an already
    // enabled SMS channel — so SMS stays off in every row here. Email/Push
    // default on. Suppress mode turns email/push off inside quiet hours;
    // HoldAndBatch keeps them on (the dispatcher holds the delivery) and only
    // in quiet hours does it set holdForQuiet.

    [Theory]
    // Window 22:00→07:00. inQuietHours selects 23:00 (inside) vs 12:00 (outside).
    // Notable + in-quiet + Suppress → suppressed → email/push off.
    [InlineData(QuietHoursBehavior.Suppress, NotificationSeverity.Notable, true, false, false)]
    // Notable + out-quiet + Suppress → not suppressed → email/push on.
    [InlineData(QuietHoursBehavior.Suppress, NotificationSeverity.Notable, false, true, true)]
    // Notable + in-quiet + HoldAndBatch → held, channels stay on.
    [InlineData(QuietHoursBehavior.HoldAndBatch, NotificationSeverity.Notable, true, true, true)]
    // Urgent + in-quiet + HoldAndBatch → bypass → channels on, not held.
    [InlineData(QuietHoursBehavior.HoldAndBatch, NotificationSeverity.Urgent, true, true, true)]
    public void Resolve_SeverityAndQuietHoursInteraction_CorrectChannels(
        QuietHoursBehavior behavior,
        NotificationSeverity severity,
        bool inQuietHours,
        bool expectedEmail,
        bool expectedPush)
    {
        var prefs = BasePrefs(
            quietHoursBehavior: behavior,
            quietHoursStart: _midnightStart,
            quietHoursEnd: _midnightEnd);
        var sub = Sub();
        var eventTimeUtc = inQuietHours ? UtcDate(23) : UtcDate(12);

        var resolved = _sut.Resolve(prefs, sub, severity, eventTimeUtc);

        Assert.True(resolved.Inbox);  // inbox always on
        Assert.Equal(expectedEmail, resolved.Email);
        Assert.Equal(expectedPush, resolved.Push);
        Assert.False(resolved.Sms);   // SMS default-off; severity does not auto-enable it
    }
}
