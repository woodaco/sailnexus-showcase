using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Services.Analytics;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Generates computed market insights (price trend, inventory health,
/// manufacturer concentration) and surfaces Python semantic-engine insights.
/// Split out of the old god <c>AnalyticsManager.Insights</c> partial
/// (T-0688 Wave C).
/// </summary>
public sealed class MarketInsightsManager : IMarketInsightsManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketInsightsManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public MarketInsightsManager(
        SailboatNexusContext context,
        ILogger<MarketInsightsManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public Task<List<MarketInsightDto>> GetMarketInsightsAsync(int limit, SegmentFilter? segment, CancellationToken cancellationToken = default)
        => GetMarketInsightsCoreAsync(limit, segment, _context, CancellationToken.None);

    public Task<List<MarketInsightDto>> GetMarketInsightsAsync(
        int limit,
        SegmentFilter? segment,
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken)
        => GetMarketInsightsCoreAsync(limit, segment, dbContext, cancellationToken);

    private async Task<List<MarketInsightDto>> GetMarketInsightsCoreAsync(
        int limit,
        SegmentFilter? segment,
        SailboatNexusContext ctx,
        CancellationToken ct)
    {
        try
        {
            _logger.LogDebug("Fetching market insights with limit {Limit}, segment {Segment}", limit, segment?.SavedSearchId);

            return await _cacheService.GetOrSetAsync(
                AnalyticsCacheKeys.MarketInsights(limit, segment?.SavedSearchId.ToString()),
                async () =>
                {
                    var nowUtc = DateTime.UtcNow;
                    var segmentedListingIds = segment == null
                        ? null
                        : await AnalyticsSegmentFilter.Apply(ctx.BoatListings.AsQueryable(), segment)
                            .Select(bl => bl.Id)
                            .ToListAsync(ct);

                    var insights = new List<MarketInsightDto>();
                    insights.AddRange(await ComputePriceTrendInsightAsync(ctx, segmentedListingIds, nowUtc, ct));
                    insights.AddRange(await ComputeInventoryHealthInsightAsync(ctx, segment, nowUtc, ct));
                    insights.AddRange(await ComputeManufacturerInsightAsync(ctx, segment, nowUtc, ct));
                    insights.AddRange(await ComposeSemanticInsightsAsync(ctx, limit, ct));

                    int id = 1;
                    foreach (var ins in insights) ins.Id = id++;

                    _logger.LogInformation("Generated {Count} market insights", insights.Count);
                    return insights
                        .OrderByDescending(i => ImpactRank(i.Impact))
                        .ThenByDescending(i => i.Confidence)
                        .Take(limit)
                        .ToList();
                },
                AnalyticsCachePolicy.MarketInsights);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching market insights");
            return new List<MarketInsightDto>();
        }
    }

    /// <summary>
    /// Market price trend insight — 30d mean vs prior-30d mean over listings
    /// with price history spanning both windows. Confidence via
    /// <see cref="ConfidenceScoring.Composite"/> (sample × variance × freshness).
    /// </summary>
    private static async Task<List<MarketInsightDto>> ComputePriceTrendInsightAsync(
        SailboatNexusContext ctx,
        List<int>? segmentedListingIds,
        DateTime nowUtc,
        CancellationToken ct)
    {
        var thirtyDaysAgo = nowUtc.AddDays(-30);
        var sixtyDaysAgo = nowUtc.AddDays(-60);

        var currentWindowQuery = ctx.PriceHistories
            .Where(ph => ph.RecordedDate >= thirtyDaysAgo && ph.RecordedDate <= nowUtc);
        if (segmentedListingIds != null)
            currentWindowQuery = currentWindowQuery.Where(ph => segmentedListingIds.Contains(ph.BoatListingId));
        var currentWindowPrices = await currentWindowQuery
            .Select(ph => new { ph.BoatListingId, ph.Price, ph.RecordedDate })
            .ToListAsync(ct);

        var previousWindowQuery = ctx.PriceHistories
            .Where(ph => ph.RecordedDate >= sixtyDaysAgo && ph.RecordedDate < thirtyDaysAgo);
        if (segmentedListingIds != null)
            previousWindowQuery = previousWindowQuery.Where(ph => segmentedListingIds.Contains(ph.BoatListingId));
        var previousWindowPrices = await previousWindowQuery
            .Select(ph => new { ph.BoatListingId, ph.Price })
            .ToListAsync(ct);

        var currentBoatIds = currentWindowPrices.Select(p => p.BoatListingId).ToHashSet();
        var previousBoatIds = previousWindowPrices.Select(p => p.BoatListingId).ToHashSet();
        var spanningIds = currentBoatIds.Intersect(previousBoatIds).ToHashSet();

        if (spanningIds.Count == 0 || currentWindowPrices.Count == 0)
            return new List<MarketInsightDto>();

        var spanCurrent = currentWindowPrices.Where(p => spanningIds.Contains(p.BoatListingId)).ToList();
        var spanPrevious = previousWindowPrices.Where(p => spanningIds.Contains(p.BoatListingId)).ToList();

        var meanCurrent = (double)spanCurrent.Average(p => p.Price);
        var meanPrevious = (double)spanPrevious.Average(p => p.Price);
        var varianceCoeff = ConfidenceScoring.CoefficientOfVariation(
            spanCurrent.Select(p => (double)p.Price).ToList());

        var mostRecentTs = currentWindowPrices.Max(p => p.RecordedDate);
        var ageHours = (nowUtc - mostRecentTs).TotalHours;
        int N = spanningIds.Count;

        var confidence = ConfidenceScoring.Composite(N, varianceCoeff, ageHours);
        var priceChangePct = meanPrevious > 0 ? (meanCurrent - meanPrevious) / meanPrevious * 100 : 0;
        var direction = priceChangePct >= 0 ? TrendDirection.Up : TrendDirection.Down;
        var impact = Math.Abs(priceChangePct) > 5 ? InsightImpact.High : InsightImpact.Medium;

        return new List<MarketInsightDto>
        {
            new()
            {
                Title = "Market Price Trend",
                Insight = $"Across {N} listings tracked over both 30-day windows, average price is {(direction == TrendDirection.Up ? "increasing" : "decreasing")} by {Math.Abs(priceChangePct):F1}% versus the prior period.",
                Confidence = confidence,
                Impact = impact.ToWire(),
                Category = InsightCategory.Pricing.ToWire(),
                GeneratedAt = nowUtc,
                RecommendedAction = priceChangePct > 0
                    ? "Consider locking in purchases before further increases"
                    : "Good time for buyers to negotiate",
                Attribution = new InsightAttribution
                {
                    SampleSize = N,
                    WindowStart = sixtyDaysAgo,
                    WindowEnd = nowUtc,
                    VarianceCoeff = varianceCoeff,
                    ComputedAtUtc = nowUtc,
                    Source = "PriceHistories (30d vs prior 30d)"
                }
            }
        };
    }

    /// <summary>
    /// Inventory health insight — active listings + new-listing turnover in
    /// the last 30d. Confidence via <see cref="ConfidenceScoring.ForInventoryHealth"/>
    /// (sample size + deviation from 10%/30d healthy-market baseline).
    /// </summary>
    private static async Task<List<MarketInsightDto>> ComputeInventoryHealthInsightAsync(
        SailboatNexusContext ctx,
        SegmentFilter? segment,
        DateTime nowUtc,
        CancellationToken ct)
    {
        var thirtyDaysAgo = nowUtc.AddDays(-30);
        var inventoryBase = AnalyticsSegmentFilter.Apply(ctx.BoatListings.AsQueryable(), segment);
        var totalListings = await inventoryBase.CountAsync(bl => bl.IsActive && !bl.IsDeleted, ct);
        var newListings = await inventoryBase.CountAsync(bl => bl.IsActive && !bl.IsDeleted && bl.FirstSeenDate >= thirtyDaysAgo, ct);

        if (totalListings <= 0)
            return new List<MarketInsightDto>();

        var newPct = (double)newListings / totalListings;
        var confidence = ConfidenceScoring.ForInventoryHealth(totalListings, newPct);
        var impact = newPct > 0.20 ? InsightImpact.High : InsightImpact.Medium;

        return new List<MarketInsightDto>
        {
            new()
            {
                Title = "Inventory Health",
                Insight = $"{newListings} new listings ({newPct * 100:F1}% of {totalListings} active) added in the last 30 days.",
                Confidence = confidence,
                Impact = impact.ToWire(),
                Category = InsightCategory.Inventory.ToWire(),
                GeneratedAt = nowUtc,
                RecommendedAction = newPct > 0.20
                    ? "Market is active with fresh inventory"
                    : "Consider expanding search criteria",
                Attribution = new InsightAttribution
                {
                    SampleSize = totalListings,
                    WindowStart = thirtyDaysAgo,
                    WindowEnd = nowUtc,
                    VarianceCoeff = Math.Abs(newPct - 0.10),
                    ComputedAtUtc = nowUtc,
                    Source = "BoatListings (active, last 30d FirstSeenDate)"
                }
            }
        };
    }

    /// <summary>
    /// Popular-manufacturer insight — top-3 makes and their Herfindahl
    /// concentration. Confidence via <see cref="ConfidenceScoring.FromConcentration"/>:
    /// heavier concentration → lower confidence (signal dominated by few).
    /// </summary>
    private static async Task<List<MarketInsightDto>> ComputeManufacturerInsightAsync(
        SailboatNexusContext ctx,
        SegmentFilter? segment,
        DateTime nowUtc,
        CancellationToken ct)
    {
        var makeCounts = await AnalyticsSegmentFilter.Apply(ctx.BoatListings.AsQueryable(), segment)
            .Where(bl => bl.IsActive && !bl.IsDeleted && !string.IsNullOrEmpty(bl.Make))
            .GroupBy(bl => bl.Make!)
            .Select(g => new { Make = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        if (makeCounts.Count == 0)
            return new List<MarketInsightDto>();

        var totalMakeCount = makeCounts.Sum(m => m.Count);
        var top3 = makeCounts.OrderByDescending(m => m.Count).Take(3).ToList();
        var top3Shares = top3.Select(m => (double)m.Count / totalMakeCount).ToList();
        var herfindahl = top3Shares.Sum(s => s * s); // 0..1
        var confidence = ConfidenceScoring.FromConcentration(herfindahl);

        return new List<MarketInsightDto>
        {
            new()
            {
                Title = "Popular Manufacturers",
                Insight = $"The most listed manufacturers are {string.Join(", ", top3.Select(m => m.Make))}.",
                Confidence = confidence,
                Impact = InsightImpact.Medium.ToWire(),
                Category = InsightCategory.Demand.ToWire(),
                GeneratedAt = nowUtc,
                RelatedMakes = top3.Select(m => m.Make).ToList(),
                Attribution = new InsightAttribution
                {
                    SampleSize = totalMakeCount,
                    WindowStart = null,
                    WindowEnd = null,
                    VarianceCoeff = herfindahl,
                    ComputedAtUtc = nowUtc,
                    Source = "BoatListings (active, grouped by Make)"
                }
            }
        };
    }

    /// <summary>
    /// Pass-through of Python semantic-engine insights. <c>ConfidenceScore</c>
    /// (0..1) is scaled to the 0..100 integer confidence we render. These run
    /// alongside the computed insights — not as a fallback.
    /// </summary>
    private static async Task<List<MarketInsightDto>> ComposeSemanticInsightsAsync(
        SailboatNexusContext ctx,
        int limit,
        CancellationToken ct)
    {
        // Over-fetch so sentinel / non-insight rows (insufficient_data,
        // "No meaningful clusters found", "Error: ...") can be filtered out
        // while still surfacing up to `limit` genuine narratives. These status
        // tokens are persisted with Success=true by the Python engine but are
        // not user-facing market analysis — they were showing up as polished
        // "Market Analysis" cards on the Analytics page.
        var candidates = await ctx.SemanticAnalysisResults
            .Where(sar => sar.Success && !string.IsNullOrEmpty(sar.InsightsSummary))
            .OrderByDescending(sar => sar.CreatedAt)
            .Take(Math.Max(limit * 5, 25))
            .ToListAsync(ct);

        var result = new List<MarketInsightDto>(Math.Min(limit, candidates.Count));
        foreach (var si in candidates)
        {
            if (result.Count >= limit) break;
            if (!IsMeaningfulSemanticInsight(si.InsightsSummary)) continue;

            var impact = si.ConfidenceScore > 0.8m
                ? InsightImpact.High
                : si.ConfidenceScore > 0.5m ? InsightImpact.Medium : InsightImpact.Low;

            result.Add(new MarketInsightDto
            {
                Title = $"Market Analysis: {si.Category ?? "General"}",
                Insight = si.InsightsSummary ?? "Analysis completed successfully.",
                Confidence = (int)Math.Round(Math.Clamp((double)si.ConfidenceScore * 100.0, 0, 100)),
                Impact = impact.ToWire(),
                Category = string.IsNullOrWhiteSpace(si.Category) ? InsightCategory.Semantic.ToWire() : si.Category,
                GeneratedAt = si.CreatedAt,
                SourceData = si.ComponentsUsed,
                RelatedMakes = AnalyticsDistributionHelpers.ParseRelatedMakes(si.Tags),
                Attribution = new InsightAttribution
                {
                    SampleSize = 1,
                    WindowStart = null,
                    WindowEnd = null,
                    VarianceCoeff = null,
                    ComputedAtUtc = si.CreatedAt,
                    Source = "SemanticAnalysisResult (Python semantic engine)"
                }
            });
        }
        return result;
    }

    /// <summary>
    /// Filters out semantic-engine status tokens and error sentinels that are
    /// persisted as "successful" analyses but are not user-facing market
    /// insights (e.g. "insufficient_data", "No meaningful clusters found",
    /// "Error: ..."). Genuine narratives like "Identified N distinct market
    /// segments…" pass through.
    /// </summary>
    private static bool IsMeaningfulSemanticInsight(string? summary)
    {
        if (string.IsNullOrWhiteSpace(summary)) return false;
        var s = summary.Trim();

        if (s.StartsWith("Error:", StringComparison.OrdinalIgnoreCase)) return false;
        if (s.StartsWith("insufficient_data", StringComparison.OrdinalIgnoreCase)) return false;
        if (s.StartsWith("No meaningful clusters", StringComparison.OrdinalIgnoreCase)) return false;
        if (s.Equals("Analysis completed successfully.", StringComparison.OrdinalIgnoreCase)) return false;

        // A real narrative is a sentence, not a single snake_case status token.
        if (!s.Contains(' ') && s.Contains('_')) return false;

        return true;
    }

    private static int ImpactRank(string impactWire) => impactWire switch
    {
        "Critical" => 3,
        "High" => 2,
        "Medium" => 1,
        "Low" => 0,
        _ => 1
    };
}
