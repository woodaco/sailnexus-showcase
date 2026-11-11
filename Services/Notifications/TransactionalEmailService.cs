using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Notifications;
using SailNexus.Hubs;
using SailNexus.Models.Alerts;
using SailNexus.Models.Notifications;
// Disambiguate — both DTOs.Notifications and Models.Notifications define
// NotificationSeverity. We want the model enum (used by NotificationEvent).
using NotificationSeverity = SailNexus.Models.Notifications.NotificationSeverity;

namespace SailNexus.Services.Notifications;

/// <summary>
/// Narrow transactional messaging service. See <see cref="ITransactionalEmailService"/>
/// for the full contract. Delegates raw email/SMS delivery to the existing
/// thin <see cref="IEmailService"/> and <see cref="ISmsService"/> wrappers;
/// this class only owns the formatted body composition and in-app
/// <see cref="NotificationEvent"/> writes for system pushes.
/// </summary>
public sealed class TransactionalEmailService : ITransactionalEmailService
{
    private readonly IEmailService _email;
    private readonly ISmsService _sms;
    private readonly SailboatNexusContext _context;
    private readonly IConfiguration _config;
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly ILogger<TransactionalEmailService> _logger;

    public TransactionalEmailService(
        IEmailService email,
        ISmsService sms,
        SailboatNexusContext context,
        IConfiguration config,
        IHubContext<NotificationHub> hubContext,
        ILogger<TransactionalEmailService> logger)
    {
        _email = email;
        _sms = sms;
        _context = context;
        _config = config;
        _hubContext = hubContext;
        _logger = logger;
    }

    // ───── Raw delivery passthroughs ─────────────────────────────────────

    public Task<bool> SendEmailAsync(string to, string subject, string htmlBody, string? plainText = null)
        => _email.SendEmailAsync(to, subject, htmlBody, isHtml: true);

    public Task<bool> SendSmsAsync(string phoneNumber, string message)
        => _sms.SendSmsAsync(phoneNumber, message);

    // ───── Lifecycle emails ──────────────────────────────────────────────

    public Task<bool> SendWelcomeEmailAsync(string email, string firstName)
    {
        var appUrl = AppBaseUrl();
        var subject = "Welcome to SailNexus!";
        var body = WrapHtml(
            "Welcome aboard!",
            $@"<p>Hi {Html(firstName)},</p>
<p>Welcome to SailNexus — your AI-powered sailboat marketplace. Start by browsing listings, saving searches, or watching boats you're interested in.</p>
<p><a href=""{appUrl}/app/dashboard"" class=""btn"">Open your dashboard</a></p>",
            accent: "#0891b2");
        return _email.SendEmailAsync(email, subject, body, isHtml: true);
    }

    public Task<bool> SendPasswordResetEmailAsync(string email, string resetToken)
        => _email.SendPasswordResetAsync(email, resetToken);

    public Task<bool> SendEmailVerificationAsync(string email, string verificationToken)
        => _email.SendEmailVerificationAsync(email, verificationToken, string.Empty);

    public Task<bool> SendAnalysisCompletedNotificationAsync(string email, string analysisType, int listingId)
    {
        var listingUrl = $"{AppBaseUrl()}/app/boat-listings/{listingId}";
        var subject = $"Your {analysisType} analysis is ready";
        var body = WrapHtml(
            $"{analysisType} analysis complete",
            $@"<p>We've finished running the {Html(analysisType)} analysis you requested. Open the listing to review the results, market position, and deal score.</p>
<p><a href=""{listingUrl}"" class=""btn"">View listing</a></p>",
            accent: "#059669");
        return _email.SendEmailAsync(email, subject, body, isHtml: true);
    }

    // ───── Submission lifecycle ──────────────────────────────────────────

    public Task<bool> SendSubmissionReceivedNotificationAsync(
        string email, string submitterName, string submissionType, string title, int submissionId)
    {
        var submissionsUrl = $"{AppBaseUrl()}/app/my-submissions";
        var subject = $"Your {submissionType} submission has been received";
        var body = WrapHtml(
            "Submission received",
            $@"<p>Hi {Html(submitterName)},</p>
<p>Thanks for your submission! We've received your <strong>{Html(submissionType)}</strong> and it's queued for review.</p>
<div class=""panel"">
  <strong>Type:</strong> {Html(submissionType)}<br/>
  <strong>Title:</strong> {Html(title)}<br/>
  <strong>Status:</strong> <span style=""color:#f59e0b;font-weight:bold"">Pending review</span>
</div>
<p>Our team typically reviews submissions within 24–48 hours. You'll get another email once it's done.</p>
<p><a href=""{submissionsUrl}"" class=""btn"">View my submissions</a></p>",
            accent: "#0891b2");
        return _email.SendEmailAsync(email, subject, body, isHtml: true);
    }

    public Task<bool> SendSubmissionApprovedNotificationAsync(
        string email, string submitterName, string submissionType, string title, int submissionId)
    {
        var viewUrl = submissionType.Equals("listing", StringComparison.OrdinalIgnoreCase)
            ? $"{AppBaseUrl()}/app/boat-listings/{submissionId}"
            : $"{AppBaseUrl()}/app/boats";
        var subject = $"Your {submissionType} has been approved!";
        var body = WrapHtml(
            "Submission approved ✔",
            $@"<p>Hi {Html(submitterName)},</p>
<p>Great news! Your <strong>{Html(submissionType)}</strong> submission has been reviewed and <strong>approved</strong>. It's now live on SailNexus.</p>
<div class=""panel"">
  <strong>Type:</strong> {Html(submissionType)}<br/>
  <strong>Title:</strong> {Html(title)}<br/>
  <strong>Status:</strong> <span style=""color:#10b981;font-weight:bold"">Approved</span>
</div>
<p><a href=""{viewUrl}"" class=""btn"">View your {Html(submissionType.ToLowerInvariant())}</a></p>",
            accent: "#059669");
        return _email.SendEmailAsync(email, subject, body, isHtml: true);
    }

    public Task<bool> SendSubmissionRejectedNotificationAsync(
        string email, string submitterName, string submissionType, string title, int submissionId, string reason)
    {
        var editUrl = submissionType.Equals("listing", StringComparison.OrdinalIgnoreCase)
            ? $"{AppBaseUrl()}/app/submit-listing?edit={submissionId}"
            : $"{AppBaseUrl()}/app/submit-model?edit={submissionId}";
        var subject = $"Update on your {submissionType} submission";
        var body = WrapHtml(
            "Submission needs updates",
            $@"<p>Hi {Html(submitterName)},</p>
<p>Your <strong>{Html(submissionType)}</strong> submission couldn't be approved as submitted. The feedback below should help you resubmit it.</p>
<div class=""panel"">
  <strong>Type:</strong> {Html(submissionType)}<br/>
  <strong>Title:</strong> {Html(title)}<br/>
  <strong>Status:</strong> <span style=""color:#ef4444;font-weight:bold"">Not approved</span>
</div>
<div class=""panel"" style=""background:#fef3c7;border-left-color:#f59e0b"">
  <strong>Reason:</strong><br/>
  {Html(reason)}
</div>
<p><a href=""{editUrl}"" class=""btn"">Edit and resubmit</a></p>",
            accent: "#dc2626");
        return _email.SendEmailAsync(email, subject, body, isHtml: true);
    }

    // ───── System broadcasts ─────────────────────────────────────────────

    public async Task<bool> SendSystemMaintenanceNotificationAsync(SystemMaintenanceNotification notification)
    {
        if (notification is null) return false;

        // System maintenance has no per-user email by default — it's an
        // inbox broadcast to every active user via a single NotificationEvent
        // write per user. For large user bases this would be a scheduled job;
        // here we just log and write to the inbox for subscribed admins.
        _logger.LogInformation(
            "SendSystemMaintenanceNotificationAsync: {Title} — {Message}",
            notification.Title, notification.Message);

        try
        {
            await _hubContext.Clients
                .Group("AdminNotifications")
                .SendAsync(SignalRMethods.Notification.SystemMaintenance, new
                {
                    title = notification.Title,
                    message = notification.Message,
                    broadcastAt = DateTime.UtcNow
                });
            return true;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "SignalR broadcast of system maintenance notification failed (invalid state)");
            return false;
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning(ex, "SignalR broadcast of system maintenance notification timed out");
            return false;
        }
    }

    public async Task<bool> SendInAppSystemNotificationAsync(
        int userId,
        string title,
        string body,
        string? actionUrl = null,
        string severity = "info")
    {
        try
        {
            var severityEnum = severity?.ToLowerInvariant() switch
            {
                "urgent" or "critical" or "high" => NotificationSeverity.Urgent,
                "notable" or "medium" => NotificationSeverity.Notable,
                _ => NotificationSeverity.Info
            };

            var payload = JsonSerializer.Serialize(new { title, body, actionUrl, severity });

            var evt = new NotificationEvent
            {
                UserId = userId,
                AlertSubscriptionId = null,
                Kind = AlertSubscriptionKind.System,
                Severity = severityEnum,
                TriggerEventType = Models.Catalog.CatalogEventType.ListingCreated, // placeholder — system events have no trigger
                CatalogDomainEventId = null,
                PrimaryBoatListingId = null,
                MatchCount = 1,
                DedupKey = $"system:{Guid.NewGuid():N}",
                Title = title,
                Body = body,
                PayloadJson = payload,
                CreatedAt = DateTime.UtcNow
            };

            _context.NotificationEvents.Add(evt);
            await _context.SaveChangesAsync();

            // Real-time push to the bell dropdown.
            var aspNetUserId = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.AspNetUserId)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrEmpty(aspNetUserId))
            {
                await _hubContext.Clients
                    .Group($"User_{aspNetUserId}")
                    .SendAsync(SignalRMethods.Notification.AlertEventReceived, new
                    {
                        id = evt.Id,
                        subscriptionKind = (byte)AlertSubscriptionKind.System,
                        severity = (byte)severityEnum,
                        title,
                        body,
                        actionUrl,
                        createdAt = evt.CreatedAt
                    });
            }

            return true;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "DB error sending in-app system notification to user {UserId}", userId);
            return false;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            _logger.LogError(ex, "SQL error sending in-app system notification to user {UserId}", userId);
            return false;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Invalid state sending in-app system notification to user {UserId}", userId);
            return false;
        }
    }

    // ───── Helpers ───────────────────────────────────────────────────────

    private string AppBaseUrl() => _config["App:BaseUrl"]?.TrimEnd('/') ?? "https://sailnexus.com";

    private static string Html(string? text) => System.Net.WebUtility.HtmlEncode(text ?? string.Empty);

    private static string WrapHtml(string heroTitle, string innerHtml, string accent)
    {
        return $@"<!DOCTYPE html>
<html><body style=""font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;line-height:1.6;color:#333;margin:0;padding:0"">
<div style=""max-width:600px;margin:0 auto;padding:20px"">
  <div style=""background:{accent};padding:30px;border-radius:12px 12px 0 0;text-align:center"">
    <h1 style=""color:#fff;margin:0;font-size:24px"">{Html(heroTitle)}</h1>
  </div>
  <div style=""background:#f8fafc;padding:30px;border-radius:0 0 12px 12px"">
    <style>
      .panel {{ background:#fff;border-left:4px solid {accent};padding:15px;margin:20px 0;border-radius:0 8px 8px 0; }}
      .btn {{ display:inline-block;background:{accent};color:#fff!important;padding:12px 24px;text-decoration:none;border-radius:8px;margin-top:20px; }}
    </style>
    {innerHtml}
    <p style=""text-align:center;color:#64748b;font-size:12px;margin-top:30px"">
      This is an automated message from SailNexus.
    </p>
  </div>
</div>
</body></html>";
    }
}
