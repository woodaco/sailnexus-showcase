using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticReadinessManager : ISemanticReadinessManager
{
    private readonly ISemanticIntelligenceReadinessService _readiness;
    private readonly IAnalysisResultService _analysisResults;
    private readonly ILogger<SemanticReadinessManager> _logger;

    public SemanticReadinessManager(
        ISemanticIntelligenceReadinessService readiness,
        IAnalysisResultService analysisResults,
        ILogger<SemanticReadinessManager> logger)
    {
        _readiness = readiness;
        _analysisResults = analysisResults;
        _logger = logger;
    }

    public async Task<int> GetBoatListingCountAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _readiness.GetBoatListingCountAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boat listing count");
            return 0;
        }
    }

    public async Task<DateTime?> GetLastSemanticAnalysisTimeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var recentAnalyses = await _analysisResults.GetRecentAnalysisResultsAsync(limit: 1);
            return recentAnalyses.FirstOrDefault()?.CreatedAt;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting last semantic analysis time");
            return null;
        }
    }

    public async Task<int> GetClusterCountAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _readiness.GetClusterCountAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting cluster count");
            return 0;
        }
    }
}
