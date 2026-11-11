namespace SailNexus.DTOs.Market;

public sealed class MarketDemandBreakdown
{
    public decimal? Score { get; init; }
    public int? TotalViewsLast30d { get; init; }
    public int? TotalFavoritesLast30d { get; init; }
    public int? BrokerInquiriesLast30d { get; init; }
    public int? ShowingRequestsLast30d { get; init; }
    public int? FinancingInquiriesLast30d { get; init; }
}
