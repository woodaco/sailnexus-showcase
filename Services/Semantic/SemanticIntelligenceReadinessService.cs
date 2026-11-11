using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.Semantic;

public sealed class SemanticIntelligenceReadinessService : ISemanticIntelligenceReadinessService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<SemanticIntelligenceReadinessService> _logger;

    public SemanticIntelligenceReadinessService(SailboatNexusContext context, ILogger<SemanticIntelligenceReadinessService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<int> GetBoatListingCountAsync()
    {
        try
        {
            return await _context.BoatListings.CountAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boat listing count");
            return 0;
        }
    }

    public async Task<int> GetClusterCountAsync()
    {
        try
        {
            return await _context.SemanticClusters.CountAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting cluster count");
            return 0;
        }
    }
}
