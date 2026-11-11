using Microsoft.Extensions.Configuration;
using SailNexus.Models.Notifications;
using SailNexus.Services.Notifications;

namespace SailNexus.Services.Alerts.Channels;

/// <summary>
/// Email channel. Delegates to the existing <see cref="IEmailService"/>
/// (SendGrid-backed). For Phase C the email body is a minimal rendering of
/// the notification's title + body + action URL — disk-based Razor templates
/// per (Kind × EventType × Severity) will replace this in a later pass per
/// plan Section 3.2.2 (deferred to keep Phase C focused on the pipeline).
/// </summary>
public sealed class EmailChannelAdapter : INotificationChannelAdapter
{
    private readonly IEmailService _emailService;
    private readonly IConfiguration _config;
    private readonly ILogger<EmailChannelAdapter> _logger;

    public EmailChannelAdapter(
        IEmailService emailService,
        IConfiguration config,
        ILogger<EmailChannelAdapter> logger)
    {
        _emailService = emailService;
        _config = config;
        _logger = logger;
    }

    private string AppBaseUrl() => _config["App:BaseUrl"]?.TrimEnd('/') ?? "https://sailnexus.com";

    public DeliveryChannel Channel => DeliveryChannel.Email;

    public async Task<ChannelSendResult> SendAsync(
        NotificationEvent evt,
        ResolvedChannelConfig config,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(config.EmailAddress))
            return ChannelSendResult.Skipped("no_email_on_file");

        var subject = evt.Severity == NotificationSeverity.Urgent
            ? $"[URGENT] {evt.Title}"
            : evt.Title;

        var body = BuildBody(evt);

        try
        {
            var sent = await _emailService.SendEmailAsync(config.EmailAddress, subject, body, isHtml: true);
            return sent
                ? ChannelSendResult.Succeeded()
                : ChannelSendResult.TransientFailure("email_service_returned_false");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "EmailChannelAdapter HTTP failure for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"email_http_exception: {ex.Message}");
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "EmailChannelAdapter timeout for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"email_timeout: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "EmailChannelAdapter invalid state for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"email_invalid_state: {ex.Message}");
        }
    }

    public async Task<ChannelSendResult> SendDigestAsync(
        DigestBatch batch,
        IReadOnlyList<NotificationEvent> events,
        ResolvedChannelConfig config,
        CancellationToken cancellationToken)
    {
        if (events.Count == 0) return ChannelSendResult.SkippedEmpty;
        if (string.IsNullOrWhiteSpace(config.EmailAddress))
            return ChannelSendResult.Skipped("no_email_on_file");

        var subject = $"SailNexus digest — {events.Count} new alert{(events.Count == 1 ? "" : "s")}";
        var body = BuildDigestBody(events);

        try
        {
            var sent = await _emailService.SendEmailAsync(config.EmailAddress, subject, body, isHtml: true);
            return sent
                ? ChannelSendResult.Succeeded()
                : ChannelSendResult.TransientFailure("email_service_returned_false");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "EmailChannelAdapter digest HTTP failure for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"email_http_exception: {ex.Message}");
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "EmailChannelAdapter digest timeout for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"email_timeout: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "EmailChannelAdapter digest invalid state for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"email_invalid_state: {ex.Message}");
        }
    }

    private string BuildBody(NotificationEvent evt)
    {
        var severityBadge = SeverityBadgeHtml(evt.Severity);
        // Deep link to the inbox detail route — the notification id is the
        // canonical anchor. Boat-specific events still surface their primary
        // listing via the inbox row's payload; routing one hop through the
        // notification page also marks the event read on view.
        var deepLink = $"{AppBaseUrl()}/app/notifications/{evt.Id}";
        return $@"<!DOCTYPE html>
<html><body style=""font-family: -apple-system, BlinkMacSystemFont, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px;"">
<h2>{severityBadge}{System.Net.WebUtility.HtmlEncode(evt.Title)}</h2>
<p>{System.Net.WebUtility.HtmlEncode(evt.Body)}</p>
<p><a href=""{deepLink}"" style=""display:inline-block;padding:10px 20px;background:#1976d2;color:#fff;text-decoration:none;border-radius:4px"">View in SailNexus</a></p>
<hr />
<p style=""color:#666;font-size:12px"">You're receiving this because you have an active alert subscription. Manage your alerts at /app/alerts.</p>
</body></html>";
    }

    private string BuildDigestBody(IReadOnlyList<NotificationEvent> events)
    {
        // Group by severity, render each group as a section. Urgent > Notable > Info.
        var grouped = events
            .GroupBy(e => e.Severity)
            .OrderByDescending(g => (byte)g.Key)
            .ToList();

        var sections = new System.Text.StringBuilder();
        foreach (var group in grouped)
        {
            var sectionTitle = group.Key switch
            {
                NotificationSeverity.Urgent => "Urgent",
                NotificationSeverity.Notable => "Notable",
                _ => "Informational",
            };
            sections.AppendLine($"<h3 style=\"margin-top:24px;border-bottom:1px solid #eee;padding-bottom:8px\">{sectionTitle} ({group.Count()})</h3>");
            sections.AppendLine("<ul style=\"padding-left:20px\">");
            foreach (var evt in group.OrderByDescending(e => e.CreatedAt))
            {
                var titleHtml = System.Net.WebUtility.HtmlEncode(evt.Title);
                var bodyHtml = System.Net.WebUtility.HtmlEncode(evt.Body);
                sections.AppendLine($"<li style=\"margin-bottom:12px\"><strong>{titleHtml}</strong><br /><span style=\"color:#555\">{bodyHtml}</span></li>");
            }
            sections.AppendLine("</ul>");
        }

        return $@"<!DOCTYPE html>
<html><body style=""font-family: -apple-system, BlinkMacSystemFont, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px;"">
<h2>Your SailNexus alerts</h2>
<p style=""color:#555"">You have {events.Count} new alert{(events.Count == 1 ? "" : "s")} since your last digest.</p>
{sections}
<p style=""margin-top:24px""><a href=""{AppBaseUrl()}/app/notifications"" style=""display:inline-block;padding:10px 20px;background:#1976d2;color:#fff;text-decoration:none;border-radius:4px"">View all in SailNexus</a></p>
<hr />
<p style=""color:#666;font-size:12px"">You're receiving this digest because you have active alert subscriptions. Adjust delivery frequency at /app/settings/notifications.</p>
</body></html>";
    }

    private static string SeverityBadgeHtml(NotificationSeverity severity) => severity switch
    {
        NotificationSeverity.Urgent => "<span style=\"color:#c62828;font-weight:bold\">[URGENT] </span>",
        NotificationSeverity.Notable => "<span style=\"color:#1565c0;font-weight:bold\">[NOTABLE] </span>",
        _ => "",
    };
}
