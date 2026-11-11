using Hangfire;
using SailNexus.DTOs.Analytics;
using SailNexus.Infrastructure;

namespace SailNexus.Jobs;

/// <summary>
/// W7-14: async warm-up runner enqueued by
/// <c>POST /api/admin/analytics/warmup</c>. The HTTP handler returns 202 with
/// the Hangfire job id; the SPA polls
/// <c>GET /api/admin/analytics/warmup/{jobId}/status</c> to read progress.
///
/// <para>
/// Per-step progress is persisted to Redis under
/// <see cref="StatusCacheKey"/>(jobId) so the status endpoint stays cheap
/// (no Hangfire storage roundtrip per poll).
/// </para>
/// </summary>
public class AnalyticsWarmupJob
{
    /// <summary>
    /// Per-step hard timeout for the price-model retrain. Mirrors the
    /// inline value the synchronous warm-up used to enforce; pulled into a
    /// constant so caller + job + tests can share it.
    /// </summary>
    public static readonly TimeSpan PriceModelRetrainTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Redis key holding the latest <see cref="AnalyticsWarmupStatus"/>
    /// snapshot for a given Hangfire job id. Trailing :{jobId} keeps each
    /// run's status independent.
    /// </summary>
    public static string StatusCacheKey(string jobId) => $"analytics:warmup:{jobId}";

    private static readonly TimeSpan StatusTtl = TimeSpan.FromHours(6);

    private readonly DailyMetricsBackgroundJob _dailyMetricsJob;
    private readonly MarketTrendAggregationJob _marketTrendJob;
    private readonly DealQualityMonitorJob _dealQualityJob;
    private readonly PriceModelRetrainJob _priceModelRetrainJob;
    private readonly ICacheService _cache;
    private readonly ILogger<AnalyticsWarmupJob> _logger;

    public AnalyticsWarmupJob(
        DailyMetricsBackgroundJob dailyMetricsJob,
        MarketTrendAggregationJob marketTrendJob,
        DealQualityMonitorJob dealQualityJob,
        PriceModelRetrainJob priceModelRetrainJob,
        ICacheService cache,
        ILogger<AnalyticsWarmupJob> logger)
    {
        _dailyMetricsJob = dailyMetricsJob;
        _marketTrendJob = marketTrendJob;
        _dealQualityJob = dealQualityJob;
        _priceModelRetrainJob = priceModelRetrainJob;
        _cache = cache;
        _logger = logger;
    }

    [Queue("maintenance")]
    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task RunAsync(string jobId, CancellationToken cancellationToken)
    {
        var started = DateTime.UtcNow;
        var status = new AnalyticsWarmupStatus
        {
            JobId = jobId,
            State = AnalyticsWarmupState.Running,
            StartedAt = started,
            Progress = new AnalyticsWarmupResponse { StartedAt = started },
        };

        await PersistAsync(jobId, status, cancellationToken);

        try
        {
            await _dailyMetricsJob.ComputeDailyMetricsAsync();
            status.Progress.DailyMetricsCompleted = true;
            await PersistAsync(jobId, status, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DailyMetricsBackgroundJob failed during warm-up");
            status.Progress.Errors.Add($"DailyMetrics: {ex.Message}");
            await PersistAsync(jobId, status, cancellationToken);
        }

        try
        {
            await _marketTrendJob.ExecuteAsync(cancellationToken);
            status.Progress.MarketTrendsCompleted = true;
            await PersistAsync(jobId, status, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MarketTrendAggregationJob failed during warm-up");
            status.Progress.Errors.Add($"MarketTrends: {ex.Message}");
            await PersistAsync(jobId, status, cancellationToken);
        }

        try
        {
            await _dealQualityJob.UpdateAllDealScoresAsync(cancellationToken);
            status.Progress.DealScoresCompleted = true;
            await PersistAsync(jobId, status, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DealQualityMonitorJob.UpdateAllDealScoresAsync failed during warm-up");
            status.Progress.Errors.Add($"DealScores: {ex.Message}");
            await PersistAsync(jobId, status, cancellationToken);
        }

        try
        {
            using var retrainCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            retrainCts.CancelAfter(PriceModelRetrainTimeout);
            await _priceModelRetrainJob.RunAsync(retrainCts.Token);
            status.Progress.PriceModelRetrainCompleted = true;
            await PersistAsync(jobId, status, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "PriceModelRetrainJob exceeded the {Timeout} warm-up budget; continuing",
                PriceModelRetrainTimeout);
            status.Progress.Errors.Add($"PriceModelRetrain: timed out after {PriceModelRetrainTimeout.TotalSeconds:F0}s");
            await PersistAsync(jobId, status, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PriceModelRetrainJob failed during warm-up");
            status.Progress.Errors.Add($"PriceModelRetrain: {ex.Message}");
            await PersistAsync(jobId, status, cancellationToken);
        }

        status.Progress.ElapsedMs = (int)(DateTime.UtcNow - started).TotalMilliseconds;
        status.CompletedAt = DateTime.UtcNow;
        status.State = status.Progress.Errors.Count == 0
            ? AnalyticsWarmupState.Succeeded
            : AnalyticsWarmupState.CompletedWithErrors;
        await PersistAsync(jobId, status, cancellationToken);
    }

    private Task PersistAsync(string jobId, AnalyticsWarmupStatus status, CancellationToken ct)
        => _cache.SetAsync(StatusCacheKey(jobId), status, StatusTtl, ct);
}
