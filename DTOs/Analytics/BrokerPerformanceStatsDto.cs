
namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO representing broker performance statistics and metrics
/// </summary>
public class BrokerPerformanceStats
{
    public int BrokerId { get; set; }

    public int ActiveListingsCount { get; set; }

    public int TotalListingsCount { get; set; }

    public decimal AverageListingPrice { get; set; }

    public decimal AverageRating { get; set; }

    public int ReviewCount { get; set; }

    public TimeSpan AverageDaysOnMarket { get; set; }

    public int ListingsSoldThisYear { get; set; }

    public decimal TotalSalesValue { get; set; }
}