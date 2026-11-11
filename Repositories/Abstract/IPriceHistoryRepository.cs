using SailNexus.Models.Listings;

namespace SailNexus.Repositories.Abstract;

public interface IPriceHistoryRepository : IGenericRepository<PriceHistory>
{
    Task<List<PriceHistory>> GetByBoatIdAsync(int boatId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get all price changes for a boat after a specific date
    /// </summary>
    Task<List<PriceHistory>> GetPriceChangesAfterDateAsync(int boatId, DateTime afterDate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the most recent price record before a specific date
    /// </summary>
    Task<PriceHistory?> GetMostRecentPriceBeforeDateAsync(int boatId, DateTime beforeDate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get all boats that had price changes since a specific date, including old and new prices
    /// </summary>
    Task<List<PriceChangeInfo>> GetBoatsWithPriceChangesSinceAsync(DateTime sinceDate, CancellationToken cancellationToken = default);
}

/// <summary>
/// Represents a price change for a boat listing
/// </summary>
public class PriceChangeInfo
{
    public int BoatListingId { get; set; }
    public decimal OldPrice { get; set; }
    public decimal NewPrice { get; set; }
    public decimal DropAmount => OldPrice - NewPrice;
    public decimal DropPercentage => OldPrice > 0 ? ((OldPrice - NewPrice) / OldPrice) * 100 : 0;
    public DateTime ChangedAt { get; set; }
    public BoatListing? BoatListing { get; set; }
}
