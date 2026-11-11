using SailNexus.Models.Analytics;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Manager interface for market comparable business logic
/// Handles the generation and management of comparable boat relationships
/// </summary>
public interface IMarketComparableManager
{
    /// <summary>
    /// Generate market comparables for a specific boat listing
    /// This finds similar boats and creates MarketComparable relationships
    /// </summary>
    Task GenerateComparablesForListingAsync(int boatListingId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Generate market comparables for all active listings
    /// This is typically run as a background job
    /// </summary>
    Task GenerateComparablesForAllListingsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Update comparables for listings where price has changed
    /// </summary>
    Task UpdateComparablesForPriceChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Get existing comparables for a listing (for display purposes)
    /// </summary>
    Task<List<MarketComparable>> GetComparablesForListingAsync(int boatListingId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clean up old/invalid comparable relationships
    /// </summary>
    Task CleanupOldComparablesAsync(CancellationToken cancellationToken = default);
}
