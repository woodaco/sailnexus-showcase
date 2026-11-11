using System.Globalization;
using System.Text;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Infrastructure;
using SailNexus.Services.Integration;

namespace SailNexus.Jobs;

/// <summary>
/// Nightly Hangfire job that exports the current BoatListings table to a CSV
/// and asks the Python scraper service to retrain the price-prediction model
/// from it. The Python side persists new <c>model.joblib</c> + <c>encoder.joblib</c>
/// + <c>metrics.json</c> artifacts and hot-reloads its in-process predictor,
/// so subsequent <see cref="IPriceModelClient.PredictAsync"/> calls (tier 2 of
/// the market-analysis cascade) immediately see the new model version.
/// </summary>
[AutomaticRetry(Attempts = 0)]
public class PriceModelRetrainJob
{
    /// <summary>
    /// Export CSV path. Both the backend container (writer) and the
    /// python-scraper container (reader) must share this directory via
    /// a bind-mount or named volume for the retrain call to succeed.
    /// </summary>
    internal const string ExportCsvPath = "/tmp/boat_listings_training.csv";

    /// <summary>
    /// Redis key holding the latest <see cref="PriceModelStatus"/> snapshot.
    /// Surfaced via <c>GET /api/admin/analytics/price-model/status</c> (W7-5).
    /// </summary>
    internal const string StatusCacheKey = "analytics:price-model:status";

    /// <summary>
    /// W11-5: Redis counter tracking consecutive low-row-count skips. When
    /// the value reaches <see cref="ConsecutiveSkipsBeforeAlert"/> the next
    /// skipped run throws, which Hangfire records as a failed job — that
    /// failed job becomes a Critical entry in the
    /// <c>AdminIncidentsController</c> board (incidents are derived from
    /// Hangfire failed-job state, not from a persisted incident table).
    /// </summary>
    internal const string SkipCounterCacheKey = "analytics:price-model:consecutive-skips";

    /// <summary>
    /// W11-5: Default threshold at which consecutive skips escalate to a
    /// Critical alarm. Three skips on a daily cron = roughly three days
    /// with insufficient training data — enough to indicate that the
    /// scrape pipeline (not just a transient gap) has stalled.
    /// </summary>
    internal const int ConsecutiveSkipsBeforeAlert = 3;

    /// <summary>
    /// W11-5: Minimum row threshold below which the job skips retrain.
    /// Kept as a constant so both the skip path and the (future) admin-
    /// surface alarm message reference one canonical value.
    /// </summary>
    internal const int MinTrainingRows = 50;

    private readonly SailboatNexusContext _context;
    private readonly IPriceModelClient _client;
    private readonly ICacheService _cache;
    private readonly ILogger<PriceModelRetrainJob> _logger;

    public PriceModelRetrainJob(
        SailboatNexusContext context,
        IPriceModelClient client,
        ICacheService cache,
        ILogger<PriceModelRetrainJob> logger)
    {
        _context = context;
        _client = client;
        _cache = cache;
        _logger = logger;
    }

    [Queue("maintenance")]
    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task RunAsync(CancellationToken ct)
    {
        _logger.LogInformation("Starting price-model retrain job");

        var rowCount = await ExportTrainingCsvAsync(ExportCsvPath, ct);
        if (rowCount < MinTrainingRows)
        {
            // W11-5: bump the consecutive-skip counter. When it crosses the
            // alert threshold, throw — Hangfire records the failure with the
            // job's method + exception type, and AdminIncidentsController
            // surfaces it as a Critical incident on the next read.
            var consecutiveSkips = await _cache.IncrementAsync(
                SkipCounterCacheKey, value: 1, expiration: TimeSpan.FromDays(30), ct);

            _logger.LogWarning(
                "Price-model retrain skipped: only {Rows} training rows available (<{Threshold} threshold). Consecutive skips: {Skips}",
                rowCount, MinTrainingRows, consecutiveSkips);

            if (consecutiveSkips >= ConsecutiveSkipsBeforeAlert)
            {
                // Throwing here lets the [AutomaticRetry(Attempts = 0)]
                // attribute on this class keep the job from spinning, while
                // Hangfire still records the exception. That's the canonical
                // path to a Critical incident — see AdminIncidentsController.
                throw new InvalidOperationException(
                    $"Price-model retrain has skipped {consecutiveSkips} consecutive runs " +
                    $"(only {rowCount} training rows available, need >= {MinTrainingRows}). " +
                    "Scrape pipeline may be stalled — investigate BoatListings ingestion.");
            }
            return;
        }

        _logger.LogInformation(
            "Exported {Rows} training rows to {Path}; calling Python retrain endpoint",
            rowCount, ExportCsvPath);

        var result = await _client.RetrainAsync(ExportCsvPath, ct);
        if (result == null)
        {
            _logger.LogWarning("Price-model retrain: Python service returned no result");
            return;
        }

        // W11-5: successful retrain clears the consecutive-skip counter so
        // the alarm only fires on *runs* of failed retrains, not on isolated
        // ones interleaved with successes.
        await _cache.RemoveAsync(SkipCounterCacheKey, ct);

        _logger.LogInformation(
            "Price-model retrain complete: version={Version} r²={R2:F4} mae={Mae:F2} " +
            "medianPctErr={MedPct:F4} n_train={NTrain} n_val={NVal} n_test={NTest}",
            result.ModelVersion, result.RSquared, result.Mae, result.MedianAbsPctErr,
            result.NTrain, result.NVal, result.NTest);

        // W7-5: persist the training snapshot under a stable Redis key so the
        // admin status endpoint can show calibration metrics without hitting
        // Python on every read.
        var status = new PriceModelStatus
        {
            ModelVersion = result.ModelVersion,
            TrainedAt = result.TrainedAt,
            R2 = result.RSquared,
            Mae = result.Mae,
            NTrain = result.NTrain,
        };
        await _cache.SetAsync(StatusCacheKey, status, expiration: null, ct);
    }

    private async Task<int> ExportTrainingCsvAsync(string path, CancellationToken ct)
    {
        var rows = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted && b.Price > 0m)
            .Select(b => new
            {
                b.Id,
                b.Make,
                b.Model,
                b.Year,
                b.LengthOverall,
                b.HullMaterial,
                b.EngineHours,
                b.City,
                b.State,
                b.Country,
                b.FirstSeenDate,
                b.Condition,
                b.Price,
            })
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("make,model,year,length_ft,hull_material,engine_hours,location_region,days_on_market,condition,equipment_flags,list_price");

        var now = DateTime.UtcNow;
        foreach (var r in rows)
        {
            var region = string.Join(" ", new[] { r.State, r.Country }
                .Where(s => !string.IsNullOrWhiteSpace(s))!);
            var daysOnMarket = (int)Math.Max(0, (now - r.FirstSeenDate).TotalDays);
            sb.Append(Csv(r.Make)).Append(',')
              .Append(Csv(r.Model)).Append(',')
              .Append(r.Year?.ToString(CultureInfo.InvariantCulture) ?? "0").Append(',')
              .Append((r.LengthOverall ?? 0m).ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(Csv(r.HullMaterial)).Append(',')
              .Append((r.EngineHours ?? 0).ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(Csv(region)).Append(',')
              .Append(daysOnMarket.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(Csv(r.Condition)).Append(',')
              .Append(Csv(string.Empty)).Append(',')
              .Append(r.Price.ToString(CultureInfo.InvariantCulture))
              .AppendLine();
        }

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await File.WriteAllTextAsync(path, sb.ToString(), ct);
        return rows.Count;
    }

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var needsQuote = value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0;
        var escaped = value.Replace("\"", "\"\"");
        return needsQuote ? $"\"{escaped}\"" : escaped;
    }
}
