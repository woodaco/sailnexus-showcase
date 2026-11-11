using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.MarketMap;
using SailNexus.Managers.Abstract;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Jobs;

/// <summary>
/// Nightly recluster of the active boat catalog so /admin/clusters and
/// /app/market-map always reflect the current shape of the market. Skips
/// itself if any clustering analysis was created in the last 24h (so a
/// manual recluster shortly before the scheduled fire doesn't double-spend
/// the LLM/Qdrant budget). NO-OP when the catalog is too small to cluster
/// meaningfully.
/// </summary>
[AutomaticRetry(Attempts = 0)]
[Queue("default")]
public class AutoReclusterJob
{
    private const int MinimumListingsForRecluster = 30;
    private static readonly TimeSpan MinimumIntervalSinceLastAnalysis = TimeSpan.FromHours(24);

    private readonly SailboatNexusContext _context;
    private readonly IMarketMapManager _marketMap;
    private readonly ILogger<AutoReclusterJob> _logger;

    public AutoReclusterJob(
        SailboatNexusContext context,
        IMarketMapManager marketMap,
        ILogger<AutoReclusterJob> logger)
    {
        _context = context;
        _marketMap = marketMap;
        _logger = logger;
    }

    public async Task RunAsync()
    {
        var activeListings = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted)
            .CountAsync();
        if (activeListings < MinimumListingsForRecluster)
        {
            _logger.LogInformation(
                "AutoRecluster: skip — only {Count} active listings (< {Min} threshold)",
                activeListings, MinimumListingsForRecluster);
            return;
        }

        var since = DateTime.UtcNow - MinimumIntervalSinceLastAnalysis;
        var recentAnalysisExists = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Where(r => r.AnalysisType == SemanticAnalysisType.Clustering
                && r.CreatedAt >= since)
            .AnyAsync();
        if (recentAnalysisExists)
        {
            _logger.LogInformation(
                "AutoRecluster: skip — a clustering analysis was created within the last 24h");
            return;
        }

        var request = new ReclusterRequest
        {
            Algorithm = ClusteringAlgorithmDto.SemanticHybrid,
            MinClusterSize = 5,
            MaxClusters = 12,
            SimilarityThreshold = 0.65,
            SemanticWeight = 0.6,
            MarketWeight = 0.4,
            EnableOutlierDetection = true,
            RandomSeed = 42,
            MaxListings = 0,
        };
        var response = await _marketMap.TriggerReclusterAsync(
            request,
            aspNetUserId: "system-auto-recluster",
            cancellationToken: CancellationToken.None);

        _logger.LogInformation(
            "AutoRecluster: enqueued recluster analysis={Analysis} alreadyRunning={Already}",
            response.AnalysisId, response.AlreadyRunning);
    }
}
