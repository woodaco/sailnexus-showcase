using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.MarketMap;
using SailNexus.Managers.Abstract;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Hosted;

/// <summary>
/// Triggers ONE default-parameter recluster after the dev/E2E seed
/// corpus is loaded so /admin/clusters has real segments to render on
/// first boot. Idempotent: any existing clustering analysis short-circuits
/// the bootstrap, so restarting the stack never produces extra reclusters.
/// NO-OP in Production.
/// </summary>
public sealed class ClusterDevBootstrapHostedService : BackgroundService
{
    private static readonly TimeSpan SeedPollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SeedPollTimeout = TimeSpan.FromMinutes(5);
    private const int MinimumListingsForBootstrap = 30;

    private readonly IServiceProvider _services;
    private readonly IHostEnvironment _env;
    private readonly ILogger<ClusterDevBootstrapHostedService> _logger;

    public ClusterDevBootstrapHostedService(
        IServiceProvider services,
        IHostEnvironment env,
        ILogger<ClusterDevBootstrapHostedService> logger)
    {
        _services = services;
        _env = env;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_env.IsProduction())
        {
            _logger.LogDebug("ClusterDevBootstrap: skipped in Production");
            return;
        }

        _logger.LogInformation("ClusterDevBootstrap: starting — waiting for seeded listings");

        var deadline = DateTime.UtcNow + SeedPollTimeout;
        var listingsReady = false;
        var bootstrapNeeded = false;

        while (!stoppingToken.IsCancellationRequested && DateTime.UtcNow < deadline)
        {
            try
            {
                using var scope = _services.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

                var listingCount = await context.BoatListings
                    .AsNoTracking()
                    .Where(b => b.IsActive && !b.IsDeleted)
                    .CountAsync(stoppingToken);

                if (listingCount < MinimumListingsForBootstrap)
                {
                    await Task.Delay(SeedPollInterval, stoppingToken);
                    continue;
                }

                listingsReady = true;

                var hasClustering = await context.SemanticAnalysisResults
                    .AsNoTracking()
                    .Where(r => r.AnalysisType == SemanticAnalysisType.Clustering)
                    .AnyAsync(stoppingToken);

                bootstrapNeeded = !hasClustering;
                break;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex,
                    "ClusterDevBootstrap: poll failed (DB not ready yet?); retrying in {Interval}s",
                    SeedPollInterval.TotalSeconds);
                await Task.Delay(SeedPollInterval, stoppingToken);
            }
        }

        if (!listingsReady)
        {
            _logger.LogWarning(
                "ClusterDevBootstrap: gave up after {Timeout}s — boat listings never reached minimum {Min}; skip recluster",
                SeedPollTimeout.TotalSeconds,
                MinimumListingsForBootstrap);
            return;
        }

        if (!bootstrapNeeded)
        {
            _logger.LogInformation("ClusterDevBootstrap: clustering analysis already exists; skip recluster");
            return;
        }

        try
        {
            using var scope = _services.CreateScope();
            var marketMap = scope.ServiceProvider.GetRequiredService<IMarketMapManager>();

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

            var response = await marketMap.TriggerReclusterAsync(
                request,
                aspNetUserId: "system-cluster-dev-bootstrap",
                cancellationToken: stoppingToken);

            _logger.LogInformation(
                "ClusterDevBootstrap: enqueued initial recluster analysis={Analysis} alreadyRunning={Already}",
                response.AnalysisId,
                response.AlreadyRunning);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClusterDevBootstrap: failed to enqueue initial recluster");
        }
    }
}
