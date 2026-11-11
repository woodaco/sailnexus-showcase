namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Statistics for notification delivery and performance
/// </summary>
public class NotificationStats
{
    /// <summary>
    /// Total number of emails sent in the time period
    /// </summary>
    public int TotalEmailsSent { get; set; }

    /// <summary>
    /// Total number of push notifications sent in the time period
    /// </summary>
    public int TotalPushNotificationsSent { get; set; }

    /// <summary>
    /// Total number of SMS messages sent in the time period
    /// </summary>
    public int TotalSmsSent { get; set; }

    /// <summary>
    /// Number of emails that were delivered successfully
    /// </summary>
    public int EmailsDelivered { get; set; }

    /// <summary>
    /// Number of emails that failed to deliver
    /// </summary>
    public int EmailsFailed { get; set; }

    /// <summary>
    /// Number of push notifications delivered successfully
    /// </summary>
    public int PushNotificationsDelivered { get; set; }

    /// <summary>
    /// Number of push notifications that failed to deliver
    /// </summary>
    public int PushNotificationsFailed { get; set; }

    /// <summary>
    /// Number of SMS messages delivered successfully
    /// </summary>
    public int SmsDelivered { get; set; }

    /// <summary>
    /// Number of SMS messages that failed to deliver
    /// </summary>
    public int SmsFailed { get; set; }

    /// <summary>
    /// Number of price alerts triggered in the time period
    /// </summary>
    public int PriceAlertsTriggered { get; set; }

    /// <summary>
    /// Number of scraper failure notifications sent
    /// </summary>
    public int ScraperFailureNotifications { get; set; }

    /// <summary>
    /// Number of system maintenance notifications sent
    /// </summary>
    public int SystemMaintenanceNotifications { get; set; }

    /// <summary>
    /// Average delivery time for emails (in seconds)
    /// </summary>
    public double AverageEmailDeliveryTime { get; set; }

    /// <summary>
    /// Average delivery time for push notifications (in seconds)
    /// </summary>
    public double AveragePushDeliveryTime { get; set; }

    /// <summary>
    /// Overall delivery success rate as a percentage
    /// </summary>
    public double OverallDeliveryRate { get; set; }

    /// <summary>
    /// Time period these stats cover (from)
    /// </summary>
    public DateTime FromDate { get; set; }

    /// <summary>
    /// Time period these stats cover (to)
    /// </summary>
    public DateTime ToDate { get; set; }

    /// <summary>
    /// Number of emails that bounced
    /// </summary>
    public int EmailsBounced { get; set; }

    /// <summary>
    /// Number of emails that were opened by recipients
    /// </summary>
    public int EmailsOpened { get; set; }

    /// <summary>
    /// Number of emails where links were clicked
    /// </summary>
    public int EmailsClicked { get; set; }

    /// <summary>
    /// Number of push notifications that were opened
    /// </summary>
    public int PushOpened { get; set; }
}