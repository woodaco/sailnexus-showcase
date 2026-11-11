using SailNexus.Models.Notifications;
using SailNexus.Services.Notifications;

namespace SailNexus.Services.Alerts.Channels;

/// <summary>
/// SMS channel. Delegates to the existing <see cref="ISmsService"/>
/// (Twilio-backed). Strict gating rules per plan Section 3.2.4:
///
/// <list type="bullet">
/// <item><description>Only fires on <see cref="NotificationSeverity.Urgent"/>
/// events. Lower severity silently skipped.</description></item>
/// <item><description>Requires phone number + SMS opt-in + verification.</description></item>
/// <item><description>Per-user rate limit: max 3 SMS per rolling 24h
/// (enforced against <c>NotificationDelivery</c> history by the dispatcher).</description></item>
/// </list>
/// </summary>
public sealed class SmsChannelAdapter : INotificationChannelAdapter
{
    private readonly ISmsService _smsService;
    private readonly ILogger<SmsChannelAdapter> _logger;

    public SmsChannelAdapter(ISmsService smsService, ILogger<SmsChannelAdapter> logger)
    {
        _smsService = smsService;
        _logger = logger;
    }

    public DeliveryChannel Channel => DeliveryChannel.Sms;

    /// <summary>
    /// SMS deliberately does not digest — Twilio bills per segment and
    /// 140-char digests would either truncate brutally or fan out into many
    /// segments. The dispatcher should never call this for an SMS delivery;
    /// PreferenceResolver guarantees SMS DigestFrequency is treated as
    /// Instant. If a stale row reaches us, return Skipped so the audit trail
    /// is clear and no surprise bill lands.
    /// </summary>
    public Task<ChannelSendResult> SendDigestAsync(
        DigestBatch batch,
        IReadOnlyList<NotificationEvent> events,
        ResolvedChannelConfig config,
        CancellationToken cancellationToken)
    {
        _logger.LogWarning(
            "SmsChannelAdapter.SendDigestAsync invoked for user {UserId} batch {BatchId} — SMS should never digest; treating as Skipped",
            config.UserId, batch.Id);
        return Task.FromResult(ChannelSendResult.Skipped("channel_doesnt_digest"));
    }

    public async Task<ChannelSendResult> SendAsync(
        NotificationEvent evt,
        ResolvedChannelConfig config,
        CancellationToken cancellationToken)
    {
        if (evt.Severity != NotificationSeverity.Urgent)
            return ChannelSendResult.Skipped("severity_below_sms_threshold");
        if (string.IsNullOrEmpty(config.PhoneE164))
            return ChannelSendResult.Skipped("no_phone_on_file");
        if (!config.SmsOptIn || !config.SmsVerified)
            return ChannelSendResult.Skipped("sms_not_opted_in");

        var body = BuildSmsBody(evt);

        try
        {
            var sent = await _smsService.SendSmsAsync(config.PhoneE164, body);
            return sent
                ? ChannelSendResult.Succeeded()
                : ChannelSendResult.TransientFailure("sms_service_returned_false");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "SmsChannelAdapter HTTP failure for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"sms_http_exception: {ex.Message}");
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "SmsChannelAdapter timeout for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"sms_timeout: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "SmsChannelAdapter invalid state for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"sms_invalid_state: {ex.Message}");
        }
    }

    private static string BuildSmsBody(NotificationEvent evt)
    {
        // SMS body: short, single line, ≤ 140 chars, includes app link.
        // The title is usually informative enough; we truncate conservatively.
        const int maxLen = 140;
        var title = evt.Title;
        if (title.Length > maxLen - 30)
            title = title[..(maxLen - 33)] + "...";

        return $"SailNexus: {title} — open the app to view.";
    }
}
