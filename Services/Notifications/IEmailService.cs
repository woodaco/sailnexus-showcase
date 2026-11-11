namespace SailNexus.Services.Notifications;

public interface IEmailService
{
    Task<bool> SendEmailAsync(string to, string subject, string body, bool isHtml = true);
    Task<bool> SendEmailAsync(List<string> recipients, string subject, string body, bool isHtml = true);
    Task<bool> SendSecurityAlertAsync(string to, string alertType, string details);
    Task<bool> SendPasswordResetAsync(string to, string resetToken);
    Task<bool> SendEmailVerificationAsync(string to, string verificationToken, string userId);
}

public interface ISmsService
{
    Task<bool> SendSmsAsync(string phoneNumber, string message);
    Task<bool> SendSecurityAlertAsync(string phoneNumber, string alertType);
    Task<bool> Send2FACodeAsync(string phoneNumber, string code);
}
