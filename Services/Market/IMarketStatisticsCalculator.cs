using SailNexus.DTOs.Market;

namespace SailNexus.Services.Market;

public interface IMarketStatisticsCalculator
{
    Task<MarketStatistics> ComputeAsync(MarketQuery query, CancellationToken cancellationToken);
}
