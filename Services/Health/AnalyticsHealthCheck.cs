using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SailNexus.Data;
using SailNexus.Services.Integration;

namespace SailNexus.Services.Health;

/// <summary>
/// Aggregated health check for the analytics subsystem. Reports four sub-checks
/// as <see cref="HealthCheckResult.Data"/> entries:
/// <list type="bullet">
///   <item><c>daily_metrics_fresh</c> — most recent <c>DailyMetrics.Date</c>
///   must be &gt;= now-26h (jobs run nightly at 2 AM UTC with 2h grace).</item>
///   <item><c>market_trends_fresh</c> — most recent <c>MarketTrend.TrendDate</c>
///   must be &gt;= now-6h (aggregation runs every 3 hours).</item>
///   <item><c>quality_coverage</c> — ratio of assessed listings to active
///   listings. Healthy &gt;= 0.5, Degraded &gt;= 0.1, Unhealthy otherwise.</item>
///   <item><c>price_model</c> — <see cref="IPriceModelClient"/> probe via a
///   trivial prediction call; null response (model unavailable) =&gt; Degraded.</item>
/// </list>
/// Overall status is the worst of the sub-checks.
/// </summary>
public sealed class AnalyticsHealthCheck : IHealthCheck
{
    // Daily metrics job runs nightly at 02:00 UTC — 24h cadence + 2h grace.
    private static readonly TimeSpan DailyMetricsMaxAge = TimeSpan.FromHours(26);
    // Market trends aggregation runs every 3 hours — allow 2x cadence before alerting.
    private static readonly TimeSpan MarketTrendsMaxAge = TimeSpan.FromHours(6);
    // Quality coverage thresholds (fraction of active listings that have a quality assessment).
    private const double QualityCoverageDegradedThreshold = 0.5;
    private const double QualityCoverageUnhealthyThreshold = 0.1;
    // Price-model probe parameters.
    private static readonly TimeSpan PriceModelProbeTimeout = TimeSpan.FromSeconds(5);
    private const double PriceModelProbeLengthFt = 30;
    // Sentinel reported in health-check data when a freshness probe finds no rows.
    private const string NoneSentinel = "none";

    private static string FormatTimestamp(DateTime? value)
        => value?.ToString("O") ?? NoneSentinel;

    private readonly SailboatNexusContext _db;
    private readonly IPriceModelClient _priceModelClient;
    private readonly ILogger<AnalyticsHealthCheck> _logger;

    public AnalyticsHealthCheck(
        SailboatNexusContext db,
        IPriceModelClient priceModelClient,
        ILogger<AnalyticsHealthCheck> logger)
    {
        _db = db;
        _priceModelClient = priceModelClient;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object>();
        var now = DateTime.UtcNow;
        var status = HealthStatus.Healthy;
        var reasons = new List<string>();

        // 1. DailyMetrics freshness
        try
        {
            var latestDaily = await _db.DailyMetrics
                .OrderByDescending(m => m.Date)
                .Select(m => (DateTime?)m.Date)
                .FirstOrDefaultAsync(cancellationToken);

            data["daily_metrics_latest"] = FormatTimestamp(latestDaily);
            if (latestDaily is null || latestDaily.Value < now - DailyMetricsMaxAge)
            {
                status = Worse(status, HealthStatus.Degraded);
                reasons.Add($"DailyMetrics stale (latest={FormatTimestamp(latestDaily)})");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AnalyticsHealthCheck: DailyMetrics probe failed");
            data["daily_metrics_error"] = ex.Message;
            status = Worse(status, HealthStatus.Unhealthy);
            reasons.Add("DailyMetrics query failed");
        }

        // 2. MarketTrends freshness (skip if table absent / pre-migration).
        try
        {
            var latestTrend = await _db.MarketTrends
                .OrderByDescending(t => t.TrendDate)
                .Select(t => (DateTime?)t.TrendDate)
                .FirstOrDefaultAsync(cancellationToken);

            data["market_trends_latest"] = FormatTimestamp(latestTrend);
            if (latestTrend is null || latestTrend.Value < now - MarketTrendsMaxAge)
            {
                status = Worse(status, HealthStatus.Degraded);
                reasons.Add($"MarketTrends stale (latest={FormatTimestamp(latestTrend)})");
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "AnalyticsHealthCheck: MarketTrends probe failed (table may not exist yet)");
            data["market_trends_status"] = "unavailable";
            // Pre-migration / table missing is tolerated: no status change.
        }

        // 3. Data-quality coverage ratio
        try
        {
            var activeListings = await _db.BoatListings.CountAsync(b => b.IsActive, cancellationToken);
            var assessedListings = await _db.DataQualityAssessments
                .Select(a => a.ListingId)
                .Distinct()
                .CountAsync(cancellationToken);

            double coverage = activeListings == 0 ? 1.0 : (double)assessedListings / activeListings;
            data["quality_coverage_ratio"] = coverage;
            data["quality_assessed_listings"] = assessedListings;
            data["quality_active_listings"] = activeListings;

            if (coverage < QualityCoverageUnhealthyThreshold)
            {
                status = Worse(status, HealthStatus.Unhealthy);
                reasons.Add($"Quality coverage below {QualityCoverageUnhealthyThreshold:P0} ({coverage:P1})");
            }
            else if (coverage < QualityCoverageDegradedThreshold)
            {
                status = Worse(status, HealthStatus.Degraded);
                reasons.Add($"Quality coverage below {QualityCoverageDegradedThreshold:P0} ({coverage:P1})");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AnalyticsHealthCheck: quality coverage probe failed");
            data["quality_coverage_error"] = ex.Message;
            status = Worse(status, HealthStatus.Degraded);
            reasons.Add("Quality coverage query failed");
        }

        // 4. Price model reachability
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(PriceModelProbeTimeout);
            var probe = await _priceModelClient.PredictAsync(
                new PythonPricePredictionFeatures(
                    Make: "HealthCheck",
                    Model: "Probe",
                    Year: now.Year,
                    LengthFt: PriceModelProbeLengthFt,
                    HullMaterial: null,
                    EngineHours: null,
                    LocationRegion: null,
                    DaysOnMarket: null,
                    Condition: null,
                    EquipmentFlags: null),
                cts.Token);

            data["price_model_reachable"] = probe is not null;
            if (probe is null)
            {
                status = Worse(status, HealthStatus.Degraded);
                reasons.Add("Price model unavailable");
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "AnalyticsHealthCheck: price model probe failed");
            data["price_model_error"] = ex.Message;
            status = Worse(status, HealthStatus.Degraded);
            reasons.Add("Price model probe failed");
        }

        var description = reasons.Count == 0 ? "analytics subsystem healthy" : string.Join("; ", reasons);
        return new HealthCheckResult(status, description, data: data);
    }

    private static HealthStatus Worse(HealthStatus current, HealthStatus candidate)
        => (HealthStatus)Math.Min((int)current, (int)candidate);
}
