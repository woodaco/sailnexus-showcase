using SailNexus.DTOs.Market;

namespace SailNexus.Services.Market;

public interface IMarketContextService
{
    Task<MarketContext> GetAsync(MarketQuery query, CancellationToken cancellationToken);
}
