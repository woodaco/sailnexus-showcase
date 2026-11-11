using SendGrid;
using SendGrid.Helpers.Mail;
using SailNexus.Infrastructure.Logging;
using System.Text.RegularExpressions;

namespace SailNexus.Services.Notifications;

public class EmailService : IEmailService
{
    private const string DefaultFromEmail = "noreply@sailboatdealfinder.com";
    private const string DefaultFromName = "SailNexus";
    private const string DefaultBaseUrl = "https://sailboatdealfinder.com";
    private const string VersionHeaderName = "X-SailNexus-Version";
    private const string VersionHeaderValue = "1.0";
    private const string DummyApiKey = "dummy-key";
    private const string PasswordResetExpiry = "1 hour";
    private const string EmailVerificationExpiry = "48 hours";
    private const string ButtonStyle = "display: inline-block; padding: 10px 20px; background-color: #007bff; color: white; text-decoration: none; border-radius: 5px;";

    private static readonly Regex EmailRegex = new(
        @"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Static one-shot guards so constructor diagnostics fire once per process,
    // not on every scoped DI resolution (i.e. every authenticated request).
    private static int s_initLogged;
    private static int s_notConfiguredLogged;

    // Throttle for the per-call "send attempted but not configured" error to
    // avoid flooding logs in environments where notifications fire frequently
    // and the operator hasn't set the SendGrid key yet.
    private static long s_lastUnconfiguredSendLogTicks;
    private static readonly TimeSpan UnconfiguredSendLogInterval = TimeSpan.FromMinutes(1);

    /// <summary>Reset one-shot log guards for unit testing.</summary>
    internal static void ResetLogGuards()
    {
        Interlocked.Exchange(ref s_initLogged, 0);
        Interlocked.Exchange(ref s_notConfiguredLogged, 0);
        Interlocked.Exchange(ref s_lastUnconfiguredSendLogTicks, 0);
    }

    private void LogUnconfiguredSendThrottled(string to)
    {
        var nowTicks = DateTime.UtcNow.Ticks;
        var lastTicks = Interlocked.Read(ref s_lastUnconfiguredSendLogTicks);
        if (nowTicks - lastTicks < UnconfiguredSendLogInterval.Ticks) return;
        if (Interlocked.CompareExchange(ref s_lastUnconfiguredSendLogTicks, nowTicks, lastTicks) != lastTicks) return;
        _logger.LogError(
            "Email send attempted but SendGrid:ApiKey is missing. Delivery will be marked failed. Recipient: {To}",
            LogRedaction.MaskEmail(to));
    }

    private readonly ILogger<EmailService> _logger;
    private readonly IConfiguration _configuration;
    private readonly ISendGridClient _sendGridClient;
    private readonly string _fromEmail;
    private readonly string _fromName;
    private readonly bool _isEnabled;

    public EmailService(ILogger<EmailService> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;

        var apiKey = _configuration["SendGrid:ApiKey"];
        _fromEmail = _configuration["SendGrid:FromEmail"] ?? DefaultFromEmail;
        _fromName = _configuration["SendGrid:FromName"] ?? DefaultFromName;
        _isEnabled = !string.IsNullOrEmpty(apiKey) && _configuration.GetValue<bool>("SendGrid:Enabled", true);

        if (_isEnabled)
        {
            _sendGridClient = new SendGridClient(apiKey);
            if (Interlocked.Exchange(ref s_initLogged, 1) == 0)
                _logger.LogInformation("SendGrid email service initialized");
        }
        else
        {
            _sendGridClient = new SendGridClient(DummyApiKey); // Prevent null reference
            if (Interlocked.Exchange(ref s_notConfiguredLogged, 1) == 0)
                _logger.LogWarning("SendGrid is not configured. Emails will not be sent.");
        }
    }

    public async Task<bool> SendEmailAsync(string to, string subject, string body, bool isHtml = true)
    {
        try
        {
            if (!IsValidEmail(to))
            {
                _logger.LogWarning("Invalid email address: {Email}", LogRedaction.MaskEmail(to));
                return false;
            }

            _logger.LogInformation("Sending email to {To} with subject: {Subject}", LogRedaction.MaskEmail(to), subject);

            if (!_isEnabled)
            {
                LogUnconfiguredSendThrottled(to);
                return false; // Misconfigured channel = real failure, not simulated success.
            }

            var from = new EmailAddress(_fromEmail, _fromName);
            var toEmail = new EmailAddress(to);
            var msg = MailHelper.CreateSingleEmail(from, toEmail, subject,
                isHtml ? null : body,
                isHtml ? body : null);

            msg.SetClickTracking(false, false);
            msg.AddHeader(VersionHeaderName, VersionHeaderValue);

            var response = await _sendGridClient.SendEmailAsync(msg);

            if (response.StatusCode == System.Net.HttpStatusCode.Accepted ||
                response.StatusCode == System.Net.HttpStatusCode.OK)
            {
                _logger.LogInformation("Email sent successfully to {To}", LogRedaction.MaskEmail(to));
                return true;
            }
            else
            {
                var responseBody = await response.Body.ReadAsStringAsync();
                _logger.LogError("Failed to send email. Status: {Status}, Body: {Body}",
                    response.StatusCode, responseBody);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending email to {To}", LogRedaction.MaskEmail(to));
            return false;
        }
    }

    public async Task<bool> SendEmailAsync(List<string> recipients, string subject, string body, bool isHtml = true)
    {
        try
        {
            _logger.LogInformation("Sending bulk email to {RecipientCount} recipients with subject: {Subject}",
                recipients.Count, subject);

            if (!_isEnabled)
            {
                LogUnconfiguredSendThrottled($"<bulk:{recipients.Count}>");
                return false;
            }

            var validRecipients = recipients.Where(IsValidEmail).ToList();
            if (validRecipients.Count == 0)
            {
                _logger.LogWarning("No valid email addresses in recipient list");
                return false;
            }

            var from = new EmailAddress(_fromEmail, _fromName);
            var msg = new SendGridMessage
            {
                From = from,
                Subject = subject
            };

            // Add recipients as BCC to protect privacy
            foreach (var recipient in validRecipients)
            {
                msg.AddBcc(recipient);
            }

            if (isHtml)
            {
                msg.HtmlContent = body;
            }
            else
            {
                msg.PlainTextContent = body;
            }

            msg.SetClickTracking(false, false);
            msg.AddHeader(VersionHeaderName, VersionHeaderValue);

            var response = await _sendGridClient.SendEmailAsync(msg);

            if (response.StatusCode == System.Net.HttpStatusCode.Accepted ||
                response.StatusCode == System.Net.HttpStatusCode.OK)
            {
                _logger.LogInformation("Bulk email sent successfully to {Count} recipients", validRecipients.Count);
                return true;
            }
            else
            {
                var responseBody = await response.Body.ReadAsStringAsync();
                _logger.LogError("Failed to send bulk email. Status: {Status}, Body: {Body}",
                    response.StatusCode, responseBody);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending bulk email");
            return false;
        }
    }

    public async Task<bool> SendSecurityAlertAsync(string to, string alertType, string details)
    {
        _logger.LogInformation("Sending security alert to {To}, type: {AlertType}", LogRedaction.MaskEmail(to), alertType);

        var subject = $"Security Alert: {alertType}";
        var body = $@"
            <h2>Security Alert</h2>
            <p><strong>Alert Type:</strong> {alertType}</p>
            <p><strong>Details:</strong> {details}</p>
            <p><strong>Time:</strong> {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC</p>
            <p>If this wasn't you, please contact support immediately.</p>
        ";

        return await SendEmailAsync(to, subject, body, true);
    }

    public async Task<bool> SendPasswordResetAsync(string to, string resetToken)
    {
        _logger.LogInformation("Sending password reset email to {To}", LogRedaction.MaskEmail(to));

        var baseUrl = _configuration["Application:BaseUrl"] ?? DefaultBaseUrl;
        // W2-1: include the email in the reset URL so the SPA can thread it
        // through to /api/auth/reset-password (which needs to resolve the
        // user — ASP.NET Identity reset tokens are validated against a
        // specific user, not standalone). The prior URL only carried the
        // token and the SPA POSTed `{token, newPassword}` with no userId,
        // breaking the whole flow.
        var resetUrl = $"{baseUrl}/reset-password?token={Uri.EscapeDataString(resetToken)}&email={Uri.EscapeDataString(to)}";

        var subject = "Password Reset Request";
        var body = $@"
            <h2>Password Reset Request</h2>
            <p>You have requested to reset your password for SailNexus.</p>
            <p>Click the link below to reset your password:</p>
            <p><a href='{resetUrl}' style='{ButtonStyle}'>Reset Password</a></p>
            <p>Or copy and paste this link: {resetUrl}</p>
            <p>This link will expire in {PasswordResetExpiry}.</p>
            <p>If you did not request this, please ignore this email.</p>
        ";

        return await SendEmailAsync(to, subject, body, true);
    }

    public async Task<bool> SendEmailVerificationAsync(string to, string verificationToken, string userId)
    {
        _logger.LogInformation("Sending email verification to {To}", LogRedaction.MaskEmail(to));

        var baseUrl = _configuration["Application:FrontendUrl"]
            ?? _configuration["Application:BaseUrl"]
            ?? DefaultBaseUrl;
        var verificationUrl = $"{baseUrl}/verify-email?token={Uri.EscapeDataString(verificationToken)}&userId={Uri.EscapeDataString(userId)}";

        var subject = "Email Verification Required";
        var body = $@"
            <h2>Welcome to SailNexus!</h2>
            <p>Please verify your email address by clicking the link below:</p>
            <p><a href='{verificationUrl}' style='{ButtonStyle}'>Verify Email</a></p>
            <p>Or copy and paste this link: {verificationUrl}</p>
            <p>This link will expire in {EmailVerificationExpiry}.</p>
            <p>Thank you for joining our sailing community!</p>
        ";

        return await SendEmailAsync(to, subject, body, true);
    }

    internal static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        try
        {
            return EmailRegex.IsMatch(email);
        }
        catch
        {
            return false;
        }
    }
}
