namespace SailNexus.Models.Alerts;

/// <summary>
/// Discriminator for polymorphic <see cref="AlertSubscription"/>. Also used
/// on <see cref="SailNexus.Models.Notifications.NotificationEvent.Kind"/>
/// for fast inbox filtering. Value 0 is reserved for system notifications
/// (welcome emails, submission lifecycle, admin broadcasts) that aren't tied
/// to any subscription. Values 1–5 map to user-created subscription kinds.
/// </summary>
public enum AlertSubscriptionKind : byte
{
    System = 0,
    BoatWatch = 1,
    SavedSearchWatch = 2,
    SimilarBoatWatch = 3,
    DealWatch = 4,
    MarketWatch = 5,
    /// <summary>
    /// Dream boat watcher: user has favorited a boat MODEL
    /// (<see cref="SailNexus.Models.Listings.UserFavoriteBoat"/>) and wants to
    /// be notified when new listings matching that make/model appear in the
    /// aggregation pipeline. Auto-created when the user adds a dream boat and
    /// auto-deleted when they remove it.
    /// </summary>
    DreamBoatWatch = 6
}
