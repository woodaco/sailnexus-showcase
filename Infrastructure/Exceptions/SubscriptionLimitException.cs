namespace SailNexus.Infrastructure.Exceptions;

/// <summary>
/// Exception thrown when a user exceeds their subscription limits.
/// Contains detailed information for displaying upgrade prompts.
/// </summary>
public class SubscriptionLimitException : Exception
{
    /// <summary>
    /// The feature that hit its limit (e.g., "alerts", "favorites", "api_calls", "scrapers").
    /// </summary>
    public string Feature { get; }

    /// <summary>
    /// Current usage count for this feature.
    /// </summary>
    public int CurrentUsage { get; }

    /// <summary>
    /// Maximum limit for this feature.
    /// </summary>
    public int Limit { get; }

    /// <summary>
    /// Suggested plan ID to upgrade to.
    /// </summary>
    public string SuggestedPlan { get; }

    /// <summary>
    /// Display name of the suggested plan.
    /// </summary>
    public string SuggestedPlanName { get; }

    /// <summary>
    /// Creates a new subscription limit exception.
    /// </summary>
    /// <param name="feature">The feature that hit its limit</param>
    /// <param name="currentUsage">Current usage count</param>
    /// <param name="limit">Maximum limit</param>
    /// <param name="suggestedPlan">Suggested plan ID to upgrade to</param>
    /// <param name="suggestedPlanName">Display name of the suggested plan</param>
    public SubscriptionLimitException(
        string feature,
        int currentUsage,
        int limit,
        string suggestedPlan,
        string suggestedPlanName)
        : base($"Subscription limit reached for {feature}: {currentUsage}/{limit}. Upgrade to {suggestedPlanName} for more.")
    {
        Feature = feature;
        CurrentUsage = currentUsage;
        Limit = limit;
        SuggestedPlan = suggestedPlan;
        SuggestedPlanName = suggestedPlanName;
    }

    /// <summary>
    /// Creates a new subscription limit exception with inner exception.
    /// </summary>
    public SubscriptionLimitException(
        string feature,
        int currentUsage,
        int limit,
        string suggestedPlan,
        string suggestedPlanName,
        Exception innerException)
        : base($"Subscription limit reached for {feature}: {currentUsage}/{limit}. Upgrade to {suggestedPlanName} for more.", innerException)
    {
        Feature = feature;
        CurrentUsage = currentUsage;
        Limit = limit;
        SuggestedPlan = suggestedPlan;
        SuggestedPlanName = suggestedPlanName;
    }
}
