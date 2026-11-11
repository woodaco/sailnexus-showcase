using SailNexus.DTOs.Notifications;

namespace SailNexus.Services.Notifications;

/// <summary>
/// Transactional messaging: lifecycle emails (welcome, password reset,
/// verification), user-submission flow notifications, analysis-completed
/// notifications, admin maintenance broadcasts, and in-app system
/// notifications (<c>NotificationEvent</c> rows with <c>Kind=System</c> and
/// <c>AlertSubscriptionId=null</c>).
///
/// User-facing alerts (BoatWatch, SavedSearchWatch, DealWatch, etc.) flow
/// through <c>AlertMatcherBackgroundService</c> and
/// <c>NotificationDispatcherBackgroundService</c>, not this service.
/// </summary>
public interface ITransactionalEmailService
{
    Task<bool> SendEmailAsync(string to, string subject, string htmlBody, string? plainText = null);

    Task<bool> SendSmsAsync(string phoneNumber, string message);

    Task<bool> SendWelcomeEmailAsync(string email, string firstName);

    Task<bool> SendPasswordResetEmailAsync(string email, string resetToken);

    Task<bool> SendEmailVerificationAsync(string email, string verificationToken);

    Task<bool> SendAnalysisCompletedNotificationAsync(string email, string analysisType, int listingId);

    Task<bool> SendSubmissionReceivedNotificationAsync(string email, string submitterName, string submissionType, string title, int submissionId);

    Task<bool> SendSubmissionApprovedNotificationAsync(string email, string submitterName, string submissionType, string title, int submissionId);

    Task<bool> SendSubmissionRejectedNotificationAsync(string email, string submitterName, string submissionType, string title, int submissionId, string reason);

    Task<bool> SendSystemMaintenanceNotificationAsync(SystemMaintenanceNotification notification);

    /// <summary>
    /// Post an in-app system notification to the user's inbox. Creates a
    /// <c>NotificationEvent</c> row with <c>Kind=System</c> and
    /// <c>AlertSubscriptionId=null</c>. Not user-subscription-driven; used
    /// for platform messages (account changes, admin broadcasts, system
    /// maintenance, feature announcements).
    /// </summary>
    Task<bool> SendInAppSystemNotificationAsync(
        int userId,
        string title,
        string body,
        string? actionUrl = null,
        string severity = "info");
}
