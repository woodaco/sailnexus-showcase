using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Models.Auth;
using SailNexus.Services.Notifications;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Notifications config hub for /admin/settings/notifications.
///
/// Centralizes channel health (web push, email, SMS) and exposes test-send
/// endpoints so an operator can validate the wiring without faking a user
/// flow. Heavy template management still lives in the channel-specific
/// admin pages (push admin at /admin/push) — this is the operational
/// "is the wiring up" surface.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/notifications")]
[Produces("application/json")]
public sealed class AdminNotificationsController : ControllerBase
{
    private readonly IEmailService _email;
    private readonly ISmsService _sms;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdminNotificationsController> _logger;

    public AdminNotificationsController(
        IEmailService email,
        ISmsService sms,
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger<AdminNotificationsController> logger)
    {
        _email = email;
        _sms = sms;
        _userManager = userManager;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet("status")]
    [ProducesResponseType(typeof(ApiResponse<NotificationsStatusDto>), StatusCodes.Status200OK)]
    public ActionResult<ApiResponse<NotificationsStatusDto>> Status()
    {
        var smtpHost = _configuration["Email:SmtpHost"] ?? _configuration["SmtpSettings:Host"];
        var smtpFrom = _configuration["Email:FromAddress"] ?? _configuration["SmtpSettings:FromAddress"];
        var sendgridKey = _configuration["SendGrid:ApiKey"];
        var twilioSid = _configuration["Twilio:AccountSid"];
        var twilioFrom = _configuration["Twilio:FromPhoneNumber"] ?? _configuration["Twilio:FromNumber"];
        var vapidPublic = _configuration["WebPush:VapidPublicKey"] ?? _configuration["VAPID:PublicKey"];

        return Ok(ApiResponse<NotificationsStatusDto>.Ok(new NotificationsStatusDto
        {
            Email = new ChannelStatusDto
            {
                Configured = !string.IsNullOrWhiteSpace(smtpHost) || !string.IsNullOrWhiteSpace(sendgridKey),
                Provider = !string.IsNullOrWhiteSpace(sendgridKey)
                    ? "SendGrid"
                    : !string.IsNullOrWhiteSpace(smtpHost) ? "SMTP" : "disabled",
                Detail = !string.IsNullOrWhiteSpace(smtpFrom) ? $"from {smtpFrom}" : null
            },
            Sms = new ChannelStatusDto
            {
                Configured = !string.IsNullOrWhiteSpace(twilioSid),
                Provider = !string.IsNullOrWhiteSpace(twilioSid) ? "Twilio" : "disabled",
                Detail = !string.IsNullOrWhiteSpace(twilioFrom) ? $"from {twilioFrom}" : null
            },
            WebPush = new ChannelStatusDto
            {
                Configured = !string.IsNullOrWhiteSpace(vapidPublic),
                Provider = !string.IsNullOrWhiteSpace(vapidPublic) ? "VAPID" : "disabled",
                Detail = null
            }
        }));
    }

    [HttpPost("test-email")]
    [ProducesResponseType(typeof(ApiResponse<TestSendResultDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<TestSendResultDto>>> TestEmail([FromBody] TestEmailRequest? body)
    {
        var to = (body?.To ?? "").Trim();
        if (string.IsNullOrEmpty(to))
        {
            // Default to the signed-in admin's email.
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return BadRequest(ApiResponse<TestSendResultDto>.ValidationError("No target email available"));
            var user = await _userManager.FindByIdAsync(userId);
            if (user?.Email is null)
                return BadRequest(ApiResponse<TestSendResultDto>.ValidationError("Signed-in user has no email on file"));
            to = user.Email;
        }

        try
        {
            var subject = "SailNexus admin test email";
            var html =
                $"<p>This is a test email triggered from the admin → settings → notifications page at {DateTime.UtcNow:O}.</p>" +
                "<p>If you're seeing this, the email channel is wired correctly.</p>";
            var ok = await _email.SendEmailAsync(to, subject, html, isHtml: true);
            _logger.LogInformation("Admin test email to {To}: {Outcome}", to, ok ? "sent" : "rejected");
            return Ok(ApiResponse<TestSendResultDto>.Ok(new TestSendResultDto
            {
                Success = ok,
                Message = ok ? $"Sent to {to}" : "Email service returned false — check provider logs."
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Test email send failed");
            return Ok(ApiResponse<TestSendResultDto>.Ok(new TestSendResultDto { Success = false, Message = ex.Message }));
        }
    }

    [HttpPost("test-sms")]
    [ProducesResponseType(typeof(ApiResponse<TestSendResultDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<TestSendResultDto>>> TestSms([FromBody] TestSmsRequest? body)
    {
        var to = (body?.To ?? "").Trim();
        if (string.IsNullOrEmpty(to))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return BadRequest(ApiResponse<TestSendResultDto>.ValidationError("No target phone available"));
            var user = await _userManager.FindByIdAsync(userId);
            if (string.IsNullOrEmpty(user?.PhoneNumber))
                return BadRequest(ApiResponse<TestSendResultDto>.ValidationError("Signed-in user has no phone number on file"));
            to = user.PhoneNumber;
        }

        try
        {
            var ok = await _sms.SendSmsAsync(to, $"SailNexus admin test SMS at {DateTime.UtcNow:O}.");
            _logger.LogInformation("Admin test SMS to {To}: {Outcome}", to, ok ? "sent" : "rejected");
            return Ok(ApiResponse<TestSendResultDto>.Ok(new TestSendResultDto
            {
                Success = ok,
                Message = ok ? $"Sent to {to}" : "SMS service returned false — check provider logs."
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Test SMS send failed");
            return Ok(ApiResponse<TestSendResultDto>.Ok(new TestSendResultDto { Success = false, Message = ex.Message }));
        }
    }
}

public sealed class ChannelStatusDto
{
    public required bool Configured { get; init; }
    public required string Provider { get; init; }
    public string? Detail { get; init; }
}

public sealed class NotificationsStatusDto
{
    public required ChannelStatusDto Email { get; init; }
    public required ChannelStatusDto Sms { get; init; }
    public required ChannelStatusDto WebPush { get; init; }
}

public sealed class TestEmailRequest
{
    public string? To { get; init; }
}

public sealed class TestSmsRequest
{
    public string? To { get; init; }
}

public sealed class TestSendResultDto
{
    public required bool Success { get; init; }
    public required string Message { get; init; }
}
