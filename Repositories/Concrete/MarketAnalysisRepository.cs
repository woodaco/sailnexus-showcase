using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository for market analysis operations including trends, pricing, and regional data.
/// Split into partial classes by responsibility under Repositories/Concrete/Market/.
/// See README there.
/// </summary>
public partial class MarketAnalysisRepository : IMarketAnalysisRepository
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketAnalysisRepository> _logger;

    public MarketAnalysisRepository(SailboatNexusContext context, ILogger<MarketAnalysisRepository> logger)
    {
        _context = context;
        _logger = logger;
    }
}
