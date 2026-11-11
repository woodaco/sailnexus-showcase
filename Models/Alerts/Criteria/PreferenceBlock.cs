using SailNexus.Models.Notifications;

namespace SailNexus.Models.Alerts.Criteria;

/// <summary>
/// JSON shape used at all three levels of the notification preference hierarchy:
/// global defaults (<c>NotificationPreferences.GlobalJson</c>), per-Kind overrides
/// (<c>NotificationPreferences.PerKindJson</c>), and per-subscription overrides
/// (<c>AlertSubscription.PreferencesOverrideJson</c>).
///
/// Resolution is a pure deep-merge: each level's non-null fields override the
/// previous level. Null fields inherit. The resolver lives in
/// <c>Services/Alerts/PreferenceResolver.cs</c> and is unit-tested in isolation.
/// </summary>
public sealed class PreferenceBlock
{
    public ChannelsBlock? Channels { get; set; }

    /// <summary>
    /// Minimum severity that fires any channel. Events below this severity are
    /// dropped entirely (inbox included). Null = inherit from parent level;
    /// the effective global default is <see cref="NotificationSeverity.Info"/>.
    /// </summary>
    public NotificationSeverity? MinSeverity { get; set; }

    /// <summary>
    /// Hard cap on deliveries per day across all channels. Null = no cap.
    /// Enforced by the dispatcher before each send.
    /// </summary>
    public int? MaxPerDay { get; set; }

    /// <summary>
    /// Whether quiet hours apply to this level. Null = inherit.
    /// </summary>
    public bool? RespectQuietHours { get; set; }
}

public sealed class ChannelsBlock
{
    public InboxChannelBlock? Inbox { get; set; }
    public EmailChannelBlock? Email { get; set; }
    public PushChannelBlock? Push { get; set; }
    public SmsChannelBlock? Sms { get; set; }
}

public sealed class InboxChannelBlock
{
    public bool? Enabled { get; set; }
}

public sealed class EmailChannelBlock
{
    public bool? Enabled { get; set; }
    public DigestFrequency? DigestMode { get; set; }

    /// <summary>
    /// Hour of day (0–23) in the user's local timezone when daily/weekly
    /// digests flush. Null = 9am default.
    /// </summary>
    public byte? DigestHour { get; set; }
}

public sealed class PushChannelBlock
{
    public bool? Enabled { get; set; }
    public DigestFrequency? DigestMode { get; set; }
}

public sealed class SmsChannelBlock
{
    public bool? Enabled { get; set; }

    /// <summary>
    /// When true (recommended default), SMS only fires for
    /// <see cref="NotificationSeverity.Urgent"/> events.
    /// </summary>
    public bool? UrgentOnly { get; set; }
}
