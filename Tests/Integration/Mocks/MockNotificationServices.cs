using SailNexus.DTOs.Notifications;
using SailNexus.Services;
using SailNexus.Services.Notifications;
using System.Collections.Concurrent;

namespace SailNexus.Tests.Integration.Mocks;

/// <summary>
/// Mock email service for testing without actually sending emails
/// </summary>
public class MockEmailService : IEmailService
{
    /// <summary>
    /// Records of emails "sent" during testing
    /// </summary>
    public ConcurrentBag<SentEmail> SentEmails { get; } = new();

    /// <summary>
    /// Controls whether email sending should simulate failure
    /// </summary>
    public bool SimulateFailure { get; set; } = false;

    public Task<bool> SendEmailAsync(string to, string subject, string body, bool isHtml = true)
    {
        if (SimulateFailure)
        {
            return Task.FromResult(false);
        }

        SentEmails.Add(new SentEmail
        {
            To = to,
            Subject = subject,
            Body = body,
            IsHtml = isHtml,
            SentAt = DateTime.UtcNow
        });

        return Task.FromResult(true);
    }

    public Task<bool> SendEmailAsync(List<string> recipients, string subject, string body, bool isHtml = true)
    {
        if (SimulateFailure)
        {
            return Task.FromResult(false);
        }

        foreach (var to in recipients)
        {
            SentEmails.Add(new SentEmail
            {
                To = to,
                Subject = subject,
                Body = body,
                IsHtml = isHtml,
                SentAt = DateTime.UtcNow
            });
        }

        return Task.FromResult(true);
    }

    public Task<bool> SendSecurityAlertAsync(string to, string alertType, string details)
    {
        if (SimulateFailure)
        {
            return Task.FromResult(false);
        }

        SentEmails.Add(new SentEmail
        {
            To = to,
            Subject = $"Security Alert: {alertType}",
            Body = details,
            IsHtml = true,
            SentAt = DateTime.UtcNow
        });

        return Task.FromResult(true);
    }

    public Task<bool> SendPasswordResetAsync(string to, string resetToken)
    {
        if (SimulateFailure)
        {
            return Task.FromResult(false);
        }

        SentEmails.Add(new SentEmail
        {
            To = to,
            Subject = "Password Reset Request",
            Body = $"Reset token: {resetToken}",
            IsHtml = true,
            SentAt = DateTime.UtcNow
        });

        return Task.FromResult(true);
    }

    public Task<bool> SendEmailVerificationAsync(string to, string verificationToken, string userId)
    {
        if (SimulateFailure)
        {
            return Task.FromResult(false);
        }

        SentEmails.Add(new SentEmail
        {
            To = to,
            Subject = "Email Verification",
            Body = $"Verification token: {verificationToken}",
            IsHtml = true,
            SentAt = DateTime.UtcNow
        });

        return Task.FromResult(true);
    }

    public void Reset()
    {
        SentEmails.Clear();
        SimulateFailure = false;
    }
}

/// <summary>
/// Record of a sent email for test verification
/// </summary>
public class SentEmail
{
    public string To { get; init; } = "";
    public string Subject { get; init; } = "";
    public string Body { get; init; } = "";
    public bool IsHtml { get; init; }
    public DateTime SentAt { get; init; }
    public string? TemplateId { get; init; }
}

/// <summary>
/// Mock SMS service for testing without actually sending SMS
/// </summary>
public class MockSmsService : ISmsService
{
    /// <summary>
    /// Records of SMS messages "sent" during testing
    /// </summary>
    public ConcurrentBag<SentSms> SentMessages { get; } = new();

    /// <summary>
    /// Controls whether SMS sending should simulate failure
    /// </summary>
    public bool SimulateFailure { get; set; } = false;

    public Task<bool> SendSmsAsync(string phoneNumber, string message)
    {
        if (SimulateFailure)
        {
            return Task.FromResult(false);
        }

        SentMessages.Add(new SentSms
        {
            PhoneNumber = phoneNumber,
            Message = message,
            SentAt = DateTime.UtcNow
        });

        return Task.FromResult(true);
    }

    public Task<bool> SendSecurityAlertAsync(string phoneNumber, string alertType)
    {
        if (SimulateFailure)
        {
            return Task.FromResult(false);
        }

        SentMessages.Add(new SentSms
        {
            PhoneNumber = phoneNumber,
            Message = $"Security Alert: {alertType}",
            SentAt = DateTime.UtcNow
        });

        return Task.FromResult(true);
    }

    public Task<bool> Send2FACodeAsync(string phoneNumber, string code)
    {
        if (SimulateFailure)
        {
            return Task.FromResult(false);
        }

        SentMessages.Add(new SentSms
        {
            PhoneNumber = phoneNumber,
            Message = $"Your 2FA code is: {code}",
            SentAt = DateTime.UtcNow
        });

        return Task.FromResult(true);
    }

    public void Reset()
    {
        SentMessages.Clear();
        SimulateFailure = false;
    }
}

/// <summary>
/// Record of a sent SMS for test verification
/// </summary>
public class SentSms
{
    public string PhoneNumber { get; init; } = "";
    public string Message { get; init; } = "";
    public DateTime SentAt { get; init; }
}

/// <summary>
/// Mock <see cref="ITransactionalEmailService"/> — the carved-out narrow service
/// that replaced the deleted <c>NotificationService</c> god object. Captures
/// every email/SMS/in-app system notification in <see cref="ConcurrentBag"/>s
/// so integration tests can assert on them.
/// </summary>
public class MockTransactionalEmailService : ITransactionalEmailService
{
    public ConcurrentBag<SentEmail> SentEmails { get; } = new();
    public ConcurrentBag<SentSms> SentSmsMessages { get; } = new();
    public ConcurrentBag<SentInAppNotification> SentInAppNotifications { get; } = new();
    public bool SimulateFailure { get; set; } = false;

    public Task<bool> SendEmailAsync(string to, string subject, string htmlBody, string? plainText = null)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentEmails.Add(new SentEmail { To = to, Subject = subject, Body = htmlBody, IsHtml = true, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendSmsAsync(string phoneNumber, string message)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentSmsMessages.Add(new SentSms { PhoneNumber = phoneNumber, Message = message, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendWelcomeEmailAsync(string email, string firstName)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentEmails.Add(new SentEmail { To = email, Subject = "Welcome to SailNexus!", Body = $"Welcome {firstName}!", IsHtml = true, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendPasswordResetEmailAsync(string email, string resetToken)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentEmails.Add(new SentEmail { To = email, Subject = "Password Reset", Body = $"Reset token: {resetToken}", IsHtml = true, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendEmailVerificationAsync(string email, string verificationToken)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentEmails.Add(new SentEmail { To = email, Subject = "Verify your email", Body = $"Verification token: {verificationToken}", IsHtml = true, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendAnalysisCompletedNotificationAsync(string email, string analysisType, int listingId)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentEmails.Add(new SentEmail { To = email, Subject = "Analysis Completed", Body = $"{analysisType} for listing {listingId}", IsHtml = true, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendSubmissionReceivedNotificationAsync(string email, string submitterName, string submissionType, string title, int submissionId)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentEmails.Add(new SentEmail { To = email, Subject = "Submission Received", Body = $"Submission {submissionId} ({submissionType}): {title}", IsHtml = true, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendSubmissionApprovedNotificationAsync(string email, string submitterName, string submissionType, string title, int submissionId)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentEmails.Add(new SentEmail { To = email, Subject = "Submission Approved", Body = $"Submission {submissionId} ({submissionType}) approved: {title}", IsHtml = true, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendSubmissionRejectedNotificationAsync(string email, string submitterName, string submissionType, string title, int submissionId, string reason)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentEmails.Add(new SentEmail { To = email, Subject = "Submission Rejected", Body = $"Submission {submissionId} rejected: {reason}", IsHtml = true, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendSystemMaintenanceNotificationAsync(SystemMaintenanceNotification notification)
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentEmails.Add(new SentEmail { To = "admin@sailnexus.com", Subject = notification.Title, Body = notification.Message, IsHtml = true, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public Task<bool> SendInAppSystemNotificationAsync(int userId, string title, string body, string? actionUrl = null, string severity = "info")
    {
        if (SimulateFailure) return Task.FromResult(false);
        SentInAppNotifications.Add(new SentInAppNotification { UserId = userId, Title = title, Body = body, ActionUrl = actionUrl, Severity = severity, SentAt = DateTime.UtcNow });
        return Task.FromResult(true);
    }

    public void Reset()
    {
        SentEmails.Clear();
        SentSmsMessages.Clear();
        SentInAppNotifications.Clear();
        SimulateFailure = false;
    }
}

/// <summary>
/// Record of an in-app system notification (Kind=System NotificationEvent row)
/// for test verification.
/// </summary>
public class SentInAppNotification
{
    public int UserId { get; init; }
    public string Title { get; init; } = "";
    public string Body { get; init; } = "";
    public string? ActionUrl { get; init; }
    public string Severity { get; init; } = "info";
    public DateTime SentAt { get; init; }
}

/// <summary>
/// Record of a SignalR notification for test verification
/// </summary>
public class SignalRNotification
{
    public string? UserId { get; init; }
    public string? GroupName { get; init; }
    public string EventName { get; init; } = "";
    public object? Payload { get; init; }
    public DateTime SentAt { get; init; }
}
