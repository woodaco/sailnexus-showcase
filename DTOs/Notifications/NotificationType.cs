namespace SailNexus.DTOs.Notifications;

public enum NotificationType
{
    // Operational / admin notifications
    ScraperEvent,
    DataQuality,
    Performance,
    Schedule,
    Security,
    System,
    Custom,

    // User-facing price alert notifications. Written to the Notifications
    // table by AlertManager when user alerts trigger so the navbar bell
    // dropdown shows a persistent inbox of alert activity (in addition to
    // email/SMS/SignalR delivery).
    PriceAlert,
    PriceDrop,
    NewListing,
    SavedSearchMatch,
    SmartAlert
}