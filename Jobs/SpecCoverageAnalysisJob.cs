using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Services.AdaptiveLearning;

namespace SailNexus.Jobs;

/// <summary>
/// Autonomous spec-coverage learning. Computes, per <c>(hostname, spec field)</c>,
/// the extraction fill-rate across recent <c>BoatListings</c> and proposes a
/// domain-wide <c>PROMPT_HINT</c> adaptive-learning rule for every spec that is
/// present on <i>some</i> of a host's listings but missing on many others — the
/// fingerprint of an inconsistent extraction-recall defect (as opposed to a spec
/// that genuinely never appears on that site).
///
/// The proposed hints flow through the canonical rule pipeline
/// (rule_proposed → <see cref="AdaptiveLearningEventConsumer"/> → rule cache →
/// <c>ExtractionPipeline._maybe_get_learned_rules</c>) and are injected into the
/// extraction prompt, lifting recall on the next scrape. The optimizer
/// deactivates hints that don't improve measured performance, so the loop is
/// self-correcting.
///
/// Thresholds come from <c>AdaptiveLearning:SpecCoverage:*</c> (appsettings), so
/// no schema change is required to tune the analyzer.
/// </summary>
[Queue("learning")]
public sealed class SpecCoverageAnalysisJob
{
    public const string JobId = "adaptive-learning-spec-coverage";

    /// <summary>Spec columns we treat as searchable + worth chasing, paired with
    /// the wire field name the extractor / prompt use.</summary>
    private static readonly IReadOnlyList<(string Field, string Label)> TrackedSpecs = new[]
    {
        ("draft", "draft"),
        ("beam", "beam"),
        ("displacement", "displacement"),
        ("hull_material", "hull material"),
        ("keel_type", "keel type"),
        ("rig_type", "rig type"),
        ("engine_type", "engine type"),
        ("cabins", "number of cabins"),
        ("fuel_capacity", "fuel capacity"),
        ("total_sail_area", "total sail area"),
    };

    private readonly SailboatNexusContext _db;
    private readonly ILearningRulePublisher _publisher;
    private readonly IConfiguration _config;
    private readonly ILogger<SpecCoverageAnalysisJob> _logger;

    public SpecCoverageAnalysisJob(
        SailboatNexusContext db,
        ILearningRulePublisher publisher,
        IConfiguration config,
        ILogger<SpecCoverageAnalysisJob> logger)
    {
        _db = db;
        _publisher = publisher;
        _config = config;
        _logger = logger;
    }

    /// <summary>Lightweight per-listing projection used for coverage aggregation.</summary>
    public sealed class ListingSpecProjection
    {
        public string? Url { get; init; }
        public decimal? Draft { get; init; }
        public decimal? Beam { get; init; }
        public decimal? Displacement { get; init; }
        public string? HullMaterial { get; init; }
        public string? KeelType { get; init; }
        public string? RigType { get; init; }
        public string? EngineType { get; init; }
        public int? Cabins { get; init; }
        public decimal? FuelCapacity { get; init; }
        public decimal? TotalSailArea { get; init; }
    }

    public sealed record SpecGap(string Host, string Field, string Label, double FillRate, int Sample);

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var section = _config.GetSection("AdaptiveLearning:SpecCoverage");
        if (!section.GetValue("Enabled", true))
        {
            _logger.LogDebug("SpecCoverageAnalysisJob: disabled via config");
            return;
        }

        var minSample = Math.Max(1, section.GetValue("MinSample", 8));
        var low = Math.Clamp(section.GetValue("LowWatermark", 0.10), 0d, 1d);
        var high = Math.Clamp(section.GetValue("HighWatermark", 0.85), 0d, 1d);
        var maxProposals = Math.Max(1, section.GetValue("MaxProposalsPerRun", 25));
        var windowDays = Math.Max(1, section.GetValue("WindowDays", 120));

        var since = DateTime.UtcNow.AddDays(-windowDays);

        var rows = await _db.BoatListings
            .AsNoTracking()
            .Where(b => !b.IsDeleted && b.IsActive
                        && b.LastSeenDate >= since
                        && b.NormalizedSourceUrl != null)
            .Select(b => new ListingSpecProjection
            {
                Url = b.NormalizedSourceUrl,
                Draft = b.Draft,
                Beam = b.Beam,
                Displacement = b.Displacement,
                HullMaterial = b.HullMaterial,
                KeelType = b.KeelType,
                RigType = b.RigType,
                EngineType = b.EngineType,
                Cabins = b.Cabins,
                FuelCapacity = b.FuelCapacity,
                TotalSailArea = b.TotalSailArea,
            })
            .ToListAsync(cancellationToken);

        var byHost = GroupByHost(rows);
        var gaps = ComputeGaps(byHost, minSample, low, high)
            .OrderByDescending(g => g.Sample)
            .ThenBy(g => g.FillRate)
            .Take(maxProposals)
            .ToList();

        var published = 0;
        foreach (var gap in gaps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var msgId = await _publisher.PublishRuleProposedAsync(BuildProposal(gap), cancellationToken);
                if (!string.IsNullOrEmpty(msgId)) published++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "SpecCoverageAnalysisJob: failed to publish hint for {Host}/{Field}",
                    gap.Host, gap.Field);
            }
        }

        _logger.LogInformation(
            "SpecCoverageAnalysisJob complete: listings={Listings} hosts={Hosts} gaps={Gaps} published={Published}",
            rows.Count, byHost.Count, gaps.Count, published);
    }

    // ------------------------------------------------------------------
    // Pure logic (unit-tested without a DB)
    // ------------------------------------------------------------------

    public static Dictionary<string, List<ListingSpecProjection>> GroupByHost(
        IEnumerable<ListingSpecProjection> rows)
    {
        var byHost = new Dictionary<string, List<ListingSpecProjection>>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var host = ExtractHost(row.Url);
            if (host is null) continue;
            if (!byHost.TryGetValue(host, out var list))
            {
                list = new List<ListingSpecProjection>();
                byHost[host] = list;
            }
            list.Add(row);
        }
        return byHost;
    }

    public static IReadOnlyList<SpecGap> ComputeGaps(
        IReadOnlyDictionary<string, List<ListingSpecProjection>> byHost,
        int minSample, double low, double high)
    {
        var gaps = new List<SpecGap>();
        foreach (var (host, items) in byHost)
        {
            if (items.Count < minSample) continue;
            foreach (var (field, label) in TrackedSpecs)
            {
                var filled = items.Count(it => IsPopulated(it, field));
                var rate = (double)filled / items.Count;
                // present sometimes (>= low) but inconsistently missed (< high)
                if (rate >= low && rate < high)
                {
                    gaps.Add(new SpecGap(host, field, label, rate, items.Count));
                }
            }
        }
        return gaps;
    }

    public static string? ExtractHost(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
        return string.IsNullOrEmpty(host) ? null : host;
    }

    public static bool IsPopulated(ListingSpecProjection p, string field) => field switch
    {
        "draft" => p.Draft is > 0m,
        "beam" => p.Beam is > 0m,
        "displacement" => p.Displacement is > 0m,
        "hull_material" => !string.IsNullOrWhiteSpace(p.HullMaterial),
        "keel_type" => !string.IsNullOrWhiteSpace(p.KeelType),
        "rig_type" => !string.IsNullOrWhiteSpace(p.RigType),
        "engine_type" => !string.IsNullOrWhiteSpace(p.EngineType),
        "cabins" => p.Cabins is > 0,
        "fuel_capacity" => p.FuelCapacity is > 0m,
        "total_sail_area" => p.TotalSailArea is > 0m,
        _ => false,
    };

    private static LearningRuleProposedPayload BuildProposal(SpecGap gap)
    {
        var label = TrackedSpecs.FirstOrDefault(s => s.Field == gap.Field).Label ?? gap.Field;
        var pct = (int)Math.Round(gap.FillRate * 100);

        var hint =
            $"On {gap.Host}, the '{label}' spec is extracted on only {pct}% of listings but " +
            $"appears on others — when it is present on this page, make sure to extract " +
            $"'{gap.Field}'. Check the full specifications/details table and watch for " +
            $"alternate labels or units.";

        var actions = JsonSerializer.SerializeToElement(new
        {
            kind = "PROMPT_HINT",
            field_name = gap.Field,
            hint,
        });
        var conditions = JsonSerializer.SerializeToElement(new
        {
            signature = "spec_coverage_gap",
            domain = gap.Host,
            field_name = gap.Field,
            fill_rate = Math.Round(gap.FillRate, 4),
            sample = gap.Sample,
        });

        // More evidence (sample) and a larger gap → higher confidence / impact.
        var confidence = (decimal)Math.Clamp(gap.Sample / 50.0, 0.2, 0.95);
        var impact = (decimal)Math.Clamp(1.0 - gap.FillRate, 0.1, 0.9);

        return new LearningRuleProposedPayload
        {
            ScraperId = 0, // domain-wide
            Domain = gap.Host,
            FieldName = gap.Field,
            RuleName = $"Improve {gap.Field} coverage on {gap.Host}",
            RuleDescription =
                $"{gap.Field} is present on {pct}% of {gap.Sample} recent {gap.Host} listings " +
                $"but missing on the rest — an extraction-recall gap.",
            RuleType = "PROMPT_HINT",
            RuleCategory = "spec_coverage",
            SourceRuleId = $"auto:spec-coverage:{gap.Host}:{gap.Field}",
            Conditions = conditions,
            Actions = actions,
            Priority = 60,
            ConfidenceScore = confidence,
            ImpactScore = impact,
            Metadata = JsonSerializer.SerializeToElement(new
            {
                source = "spec_coverage_analysis",
                generatedAt = DateTime.UtcNow,
            }),
        };
    }
}

/// <summary>
/// (Re)registers <see cref="SpecCoverageAnalysisJob"/> on a recurring schedule.
/// Called from <c>Program.cs</c> startup alongside the other adaptive-learning
/// jobs.
/// </summary>
public static class SpecCoverageRecurringJobScheduler
{
    public static void Register()
    {
        RecurringJob.AddOrUpdate<SpecCoverageAnalysisJob>(
            SpecCoverageAnalysisJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily(),
            new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });
    }
}
