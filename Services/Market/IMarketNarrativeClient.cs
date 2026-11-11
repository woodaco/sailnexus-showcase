using SailNexus.DTOs.Market;

namespace SailNexus.Services.Market;

public interface IMarketNarrativeClient
{
    Task<MarketNarrative> GenerateAsync(
        MarketStatistics statistics,
        MarketQuery filters,
        CancellationToken cancellationToken);
}
