using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Market;
using SailNexus.Engines.Abstract;
using SailNexus.Infrastructure;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Services.Market;

namespace SailNexus.Engines.Concrete;

public class DealAnalysisEngine : IDealAnalysisEngine
{
    private readonly ILLMEngine _llmEngine;
    private readonly SailboatNexusContext _context;
    private readonly IHostEnvironment _environment;
    private readonly IMemoryCache _cache;
    private readonly ILogger<DealAnalysisEngine> _logger;

    private const string SegmentPeriodType = "Rolling90d";

    // Global active-listing average $/ft, used as the fallback market reference
    // when no MarketTrend segment exists for the boat. Cached for 5 minutes so
    // a single /app/deals page load (which fans out into a batch of analyses)
    // hits the DB at most once.
    private const string GlobalMarketAvgCacheKey = "DealAnalysisEngine:GlobalMarketAvgPricePerFoot";
    private static readonly TimeSpan GlobalMarketAvgTtl = TimeSpan.FromMinutes(5);

    private static readonly IReadOnlyDictionary<string, int> EquipmentValueMap =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["radar"] = 3,
            ["autopilot"] = 3,
            ["solar"] = 4,
            ["watermaker"] = 5,
            ["generator"] = 2,
            ["gps"] = 2,
            ["chartplotter"] = 3,
        };

    public DealAnalysisEngine(
        ILLMEngine llmEngine,
        SailboatNexusContext context,
        IHostEnvironment environment,
        IMemoryCache cache,
        ILogger<DealAnalysisEngine> logger)
    {
        _llmEngine = llmEngine;
        _context = context;
        _environment = environment;
        _cache = cache;
        _logger = logger;
    }

    /// <inheritdoc />
    public decimal CalculateDealScore(BoatListing boat)
    {
        ArgumentNullException.ThrowIfNull(boat);

        // Heuristic-only path: no segment lookup. Used by legacy synchronous
        // LINQ scoring loops (RecommendationEngine, seeders). Async callers
        // should use CalculateDealScoreAsync for segment-aware scoring.
        var score = 50m;

        if (boat.Price > 0 && boat.LengthOverall > 0)
        {
            var pricePerFoot = boat.Price / boat.LengthOverall.Value;
            if (pricePerFoot < 5000) score += 20;
            else if (pricePerFoot < 8000) score += 10;
            else if (pricePerFoot > 15000) score -= 10;
        }

        if (boat.Year.HasValue)
        {
            var age = DateTime.UtcNow.Year - boat.Year.Value;
            if (age >= 0 && age < 10) score += 15;
            else if (age >= 10 && age < 20) score += 5;
            else if (age > 30) score -= 10;
        }

        if (boat.BlueWaterRating?.OverallScore > 0)
        {
            var clampedRating = Math.Min(100m, Math.Max(0m, boat.BlueWaterRating.OverallScore));
            score += (clampedRating / 100m) * 15m;
        }

        // W6-11: detect a real price reduction by comparing ordered
        // PriceHistory entries in the trailing 30-day window. The previous
        // implementation matched `Notes.Contains("reduced")`, which only
        // fired when the scraper happened to write that exact note — many
        // sources don't. The history-based check is source-agnostic.
        var hasRecentPriceReduction = HasRecentPriceReduction(boat.PriceHistories);

        if (hasRecentPriceReduction)
            score += 10;

        if (boat.Equipment is { Count: > 0 })
        {
            var valuableEquipment = new[] { "radar", "autopilot", "gps", "solar", "wind", "generator" };
            var equipmentText = string.Join(" ", boat.Equipment).ToLowerInvariant();
            var equipmentScore = valuableEquipment.Count(eq => equipmentText.Contains(eq)) * 2;
            score += equipmentScore;
        }

        return Math.Max(0m, Math.Min(100m, score));
    }

    /// <inheritdoc />
    public Task<(decimal Score, ScoreBasis Basis)> CalculateDealScoreAsync(
        BoatListing boat,
        CancellationToken cancellationToken = default)
        => CalculateDealScoreAsync(boat, segment: null, cancellationToken);

    /// <summary>
    /// Internal segment-aware scorer. Callers that have already loaded the
    /// market segment (e.g. <see cref="GenerateDealAnalysisAsync"/>) pass it
    /// in to avoid a second DB roundtrip per boat.
    /// </summary>
    private async Task<(decimal Score, ScoreBasis Basis)> CalculateDealScoreAsync(
        BoatListing boat,
        MarketTrend? segment,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(boat);

        var basis = new ScoreBasis
        {
            AsOfUtc = DateTime.UtcNow,
            Status = "Ok",
        };

        segment ??= await LoadSegmentAsync(boat, cancellationToken);
        if (segment is not null)
        {
            basis.SegmentKey = segment.SegmentKey;
            basis.SampleSize = segment.ActiveListingCount;
            basis.AsOfUtc = segment.TrendDate;
            basis.AvailableInputs.Add("segment");
        }

        var score = 50m;

        // 1) Price per foot vs segment
        if (segment is not null
            && boat.LengthOverall.HasValue
            && boat.LengthOverall.Value > 0
            && boat.Price > 0
            && segment.AveragePricePerFoot > 0)
        {
            var ppf = boat.Price / boat.LengthOverall.Value;
            var reference = segment.AveragePricePerFoot;
            if (ppf < reference * 0.85m) score += 25;
            else if (ppf < reference * 0.95m) score += 15;
            else if (ppf > reference * 1.15m) score -= 15;
            else score += 5;

            if (!basis.AvailableInputs.Contains("pricePerFoot"))
                basis.AvailableInputs.Add("pricePerFoot");
        }

        // 2) Age
        if (boat.Year.HasValue)
        {
            var age = DateTime.UtcNow.Year - boat.Year.Value;
            if (age >= 0 && age < 5) score += 20;
            else if (age >= 5 && age < 15) score += 10;
            else if (age > 35) score -= 15;
            basis.AvailableInputs.Add("age");
        }

        // 3) Blue water rating
        if (boat.BlueWaterRating is { OverallScore: > 0 } bwr)
        {
            // OverallScore is stored on a 0-10 sea-keeper scale in some seeds and a
            // 0-100 scale in others. Normalise to 0-10 before applying thresholds.
            var normalised = bwr.OverallScore > 10m ? bwr.OverallScore / 10m : bwr.OverallScore;
            if (normalised >= 8m) score += 15;
            else if (normalised <= 4m) score -= 10;
            basis.AvailableInputs.Add("blueWaterRating");
        }

        // 4) Recent price drop (true 30-day delta)
        var pct30d = ComputePriceChangePercent30d(boat);
        if (pct30d.HasValue)
        {
            if (pct30d.Value < -10m) score += 15;
            else if (pct30d.Value > 15m) score -= 10;
            basis.AvailableInputs.Add("priceHistory");
        }

        // 5) Equipment value
        if (boat.Equipment is { Count: > 0 })
        {
            var equipmentScore = 0;
            foreach (var item in boat.Equipment)
            {
                if (string.IsNullOrWhiteSpace(item)) continue;
                foreach (var kvp in EquipmentValueMap)
                {
                    if (item.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        equipmentScore += kvp.Value;
                        break;
                    }
                }
            }
            if (equipmentScore > 0)
            {
                score += Math.Min(15, equipmentScore);
                basis.AvailableInputs.Add("equipment");
            }
        }

        if (basis.AvailableInputs.Count == 0)
        {
            basis.Status = "InsufficientData";
            basis.StatusReason = "no_inputs_available";
        }

        var clamped = Math.Max(0m, Math.Min(100m, score));
        return (clamped, basis);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<int, (decimal Score, ScoreBasis Basis)>> CalculateDealScoresAsync(
        IReadOnlyCollection<BoatListing> boats,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(boats);

        var result = new Dictionary<int, (decimal Score, ScoreBasis Basis)>(boats.Count);
        if (boats.Count == 0)
        {
            return result;
        }

        // Build the per-boat segment-key lookup, then fetch every distinct
        // segment in a single DB roundtrip. Previously each boat in the grid
        // ran its own SELECT against MarketTrends (the dominant cost behind
        // /api/recommendations/personalized's 50s baseline and /app/deals's
        // 25s render).
        var segmentKeysByBoat = new Dictionary<int, string?>(boats.Count);
        foreach (var boat in boats)
        {
            segmentKeysByBoat[boat.Id] = TryBuildSegmentKey(boat);
        }

        var distinctKeys = segmentKeysByBoat.Values
            .Where(k => !string.IsNullOrEmpty(k))
            .Select(k => k!)
            .Distinct()
            .ToList();

        var segmentsByKey = new Dictionary<string, MarketTrend>(StringComparer.Ordinal);
        if (distinctKeys.Count > 0)
        {
            try
            {
                var rows = await _context.MarketTrends
                    .AsNoTracking()
                    .Where(t => distinctKeys.Contains(t.SegmentKey) && t.PeriodType == SegmentPeriodType)
                    .ToListAsync(cancellationToken);

                // Keep only the freshest row per segment key (the per-boat path
                // uses OrderByDescending(TrendDate).FirstOrDefault — match that).
                segmentsByKey = rows
                    .GroupBy(t => t.SegmentKey, StringComparer.Ordinal)
                    .ToDictionary(
                        g => g.Key,
                        g => g.OrderByDescending(t => t.TrendDate).First(),
                        StringComparer.Ordinal);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Batch MarketTrend lookup failed for {Count} segment keys; falling back to no-segment scoring",
                    distinctKeys.Count);
            }
        }

        foreach (var boat in boats)
        {
            cancellationToken.ThrowIfCancellationRequested();

            MarketTrend? segment = null;
            if (segmentKeysByBoat.TryGetValue(boat.Id, out var key)
                && !string.IsNullOrEmpty(key)
                && segmentsByKey.TryGetValue(key!, out var found))
            {
                segment = found;
            }

            result[boat.Id] = await CalculateDealScoreAsync(boat, segment, cancellationToken);
        }

        return result;
    }

    /// <summary>
    /// Compute the segment key for a boat without hitting the DB. Returns null
    /// for boats whose make/model aren't populated (no segment possible).
    /// </summary>
    private static string? TryBuildSegmentKey(BoatListing boat)
    {
        if (string.IsNullOrWhiteSpace(boat.Make) || string.IsNullOrWhiteSpace(boat.Model))
            return null;

        var locations = !string.IsNullOrWhiteSpace(boat.State)
            ? new[] { boat.State! }
            : Array.Empty<string>();

        var query = new MarketQuery(
            MinPrice: null,
            MaxPrice: null,
            MinLengthFt: null,
            MaxLengthFt: null,
            Make: boat.Make,
            Model: boat.Model,
            Locations: locations,
            TopCount: 5);

        return MarketSegmentKey.Compute(query);
    }

    private async Task<MarketTrend?> LoadSegmentAsync(BoatListing boat, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(boat.Make) || string.IsNullOrWhiteSpace(boat.Model))
            return null;

        var locations = !string.IsNullOrWhiteSpace(boat.State)
            ? new[] { boat.State! }
            : Array.Empty<string>();

        var query = new MarketQuery(
            MinPrice: null,
            MaxPrice: null,
            MinLengthFt: null,
            MaxLengthFt: null,
            Make: boat.Make,
            Model: boat.Model,
            Locations: locations,
            TopCount: 5);

        var segmentKey = MarketSegmentKey.Compute(query);

        try
        {
            return await _context.MarketTrends
                .Where(t => t.SegmentKey == segmentKey && t.PeriodType == SegmentPeriodType)
                .OrderByDescending(t => t.TrendDate)
                .FirstOrDefaultAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to load MarketTrend segment {SegmentKey} for boat {BoatId}; falling back to no-segment scoring",
                segmentKey, boat.Id);
            return null;
        }
    }

    /// <summary>
    /// Fallback market $/ft when no MarketTrend segment exists for the boat.
    /// Computed from active, non-deleted listings with valid price + length;
    /// cached for 5 minutes so a Deal Finder batch hits the DB once, not N
    /// times. Returns 0 when the catalog has no qualifying listings (caller
    /// treats 0 as "no reference available" and hides the vs-market tile).
    /// </summary>
    private async Task<decimal> GetGlobalMarketAvgPricePerFootAsync(CancellationToken ct)
    {
        if (_cache.TryGetValue<decimal>(GlobalMarketAvgCacheKey, out var cached))
        {
            return cached;
        }

        try
        {
            var avg = await _context.BoatListings
                .AsNoTracking()
                .Where(b => b.IsActive
                            && !b.IsDeleted
                            && b.Price > 0m
                            && b.LengthOverall.HasValue
                            && b.LengthOverall.Value > 0m)
                .AverageAsync(b => (decimal?)(b.Price / b.LengthOverall!.Value), ct);

            var result = avg.HasValue ? Math.Round(avg.Value, 2) : 0m;
            _cache.Set(GlobalMarketAvgCacheKey, result, GlobalMarketAvgTtl);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to compute global market avg $/ft; returning 0");
            return 0m;
        }
    }

    private static decimal? ComputePriceChangePercent30d(BoatListing boat)
    {
        if (boat.PriceHistories is null || boat.PriceHistories.Count == 0) return null;

        var ordered = boat.PriceHistories
            .Where(p => p.Price > 0)
            .OrderBy(p => p.RecordedDate)
            .ToList();
        if (ordered.Count == 0) return null;

        var current = ordered.Last();
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);

        // Pick the latest entry that is at least 30 days older than the current one,
        // or the oldest entry if no such anchor exists.
        var anchor = ordered
            .Where(p => p.RecordedDate <= thirtyDaysAgo)
            .OrderByDescending(p => p.RecordedDate)
            .FirstOrDefault() ?? ordered.First();

        if (anchor.Price <= 0 || ReferenceEquals(anchor, current)) return null;

        return (current.Price - anchor.Price) / anchor.Price * 100m;
    }

    /// <summary>
    /// W6-11: did the listing's price actually drop within the trailing 30
    /// days? Walks the ordered price-history series and returns true iff the
    /// most-recent entry within the window is strictly lower than the
    /// previous one (or strictly lower than the most-recent entry just before
    /// the window opened, so a drop that lands exactly inside the window is
    /// caught). Source-agnostic — no string-matching against scraper notes.
    /// </summary>
    private static bool HasRecentPriceReduction(IEnumerable<SailNexus.Models.Listings.PriceHistory>? histories)
    {
        if (histories is null) return false;

        var ordered = histories
            .Where(p => p.Price > 0)
            .OrderBy(p => p.RecordedDate)
            .ToList();
        if (ordered.Count < 2) return false;

        var cutoff = DateTime.UtcNow.AddDays(-30);
        for (int i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1];
            var curr = ordered[i];
            if (curr.RecordedDate <= cutoff) continue;
            if (curr.Price < prev.Price) return true;
        }
        return false;
    }

    public async Task<DealAnalysisResult> GenerateDealAnalysisAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        var result = await GenerateDealAnalysisSkeletonAsync(boat, cancellationToken);
        await PopulateNarrativeAsync(boat, result, cancellationToken);
        return result;
    }

    /// <inheritdoc />
    public async Task<DealAnalysisResult> GenerateDealAnalysisSkeletonAsync(
        BoatListing boat,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(boat);

        // Load the market segment ONCE up-front. Both the scorer
        // (CalculateDealScoreAsync) and the vs-market tile below need the same
        // segment row; the previous shape hit the MarketTrends table twice per
        // boat, doubling DB roundtrips during /app/deals batch loads.
        var segment = await LoadSegmentAsync(boat, cancellationToken);

        var (score, basis) = await CalculateDealScoreAsync(boat, segment, cancellationToken);

        var result = new DealAnalysisResult
        {
            BoatId = boat.Id,
            DealScore = score,
            DealScoreBasis = basis,
            GeneratedAt = DateTime.UtcNow
        };

        if (boat.LengthOverall.HasValue && boat.LengthOverall > 0)
        {
            // Round to whole dollars — sub-cent precision on $/ft is noise and
            // breaks the SPA's compact price formatter (which renders "$769.231/ft"
            // because `Number.toLocaleString()` faithfully preserves three decimals).
            result.PricePerFoot = Math.Round(boat.Price / boat.LengthOverall.Value, 0);

            // Real market average: prefer the make/model segment (Rolling90d
            // MarketTrend used by the score), fall back to a 5-min-cached
            // global active-listings $/ft, and only zero-out PriceVsMarket if
            // we genuinely have no reference (so the SPA can hide the tile
            // instead of rendering a misleading delta vs a fake $8K constant).
            var marketAvgPricePerFoot = segment is { AveragePricePerFoot: > 0 }
                ? segment.AveragePricePerFoot
                : await GetGlobalMarketAvgPricePerFootAsync(cancellationToken);

            result.PriceVsMarket = marketAvgPricePerFoot > 0
                ? Math.Round(((result.PricePerFoot - marketAvgPricePerFoot) / marketAvgPricePerFoot) * 100m, 1)
                : 0m;
        }

        if (boat.PriceHistories?.Any() == true)
        {
            var priceChanges = boat.PriceHistories.OrderBy(p => p.RecordedDate).ToList();
            if (priceChanges.Count > 1)
            {
                var firstPrice = priceChanges.First().Price;
                var currentPrice = priceChanges.Last().Price;
                // Guard against division by zero when first price is 0 or missing
                result.PriceChangePercent = firstPrice > 0
                    ? ((currentPrice - firstPrice) / firstPrice) * 100
                    : 0;
                result.HasRecentPriceReduction = HasRecentPriceReduction(priceChanges);
            }
        }

        PopulateStructuredInsights(boat, result, segment);

        return result;
    }

    /// <summary>
    /// Fills the structured, render-ready fields the SPA's deal-explanation
    /// panel consumes: market comparison (segment distribution + price
    /// percentile), days-on-market, and the strengths / concerns /
    /// recommendation buckets. All derived deterministically from metrics
    /// already computed on <paramref name="result"/> plus the segment — no
    /// LLM call, so these are always populated even when the narrative
    /// generation times out or falls back.
    /// </summary>
    private static void PopulateStructuredInsights(
        BoatListing boat,
        DealAnalysisResult result,
        MarketTrend? segment)
    {
        // Days on market from first-seen timestamp.
        result.DaysOnMarket = (int)Math.Max(0, (DateTime.UtcNow - boat.FirstSeenDate).TotalDays);

        // Market comparison — only meaningful when we have a segment with
        // real listings. SampleSize == 0 tells the SPA to hide the card.
        if (segment is { ActiveListingCount: > 0 })
        {
            decimal percentile = 50m;
            if (segment.MaxPrice > segment.MinPrice && boat.Price > 0)
            {
                var raw = (boat.Price - segment.MinPrice) / (segment.MaxPrice - segment.MinPrice) * 100m;
                percentile = Math.Round(Math.Clamp(raw, 0m, 100m), 0);
            }

            result.MarketComparison = new MarketComparison
            {
                AveragePrice = Math.Round(segment.AveragePrice, 0),
                MedianPrice = Math.Round(segment.MedianPrice, 0),
                MinPrice = Math.Round(segment.MinPrice, 0),
                MaxPrice = Math.Round(segment.MaxPrice, 0),
                SampleSize = segment.ActiveListingCount,
                Percentile = percentile,
            };
        }

        var age = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : (int?)null;

        // Strengths — positives a buyer cares about.
        var strengths = result.Strengths;
        if (result.PriceVsMarket <= -3m)
            strengths.Add($"Priced {Math.Abs(result.PriceVsMarket):0.#}% below the segment's average $/ft");
        if (result.PricePerFoot > 0 && result.PricePerFoot < 5000m)
            strengths.Add($"Competitive value at ${result.PricePerFoot:N0}/ft");
        if (result.HasRecentPriceReduction)
            strengths.Add("Seller recently reduced the price — signals motivation and negotiation room");
        if (age is >= 0 and < 10)
            strengths.Add($"Modern build ({boat.Year}) — current systems and less deferred maintenance");
        if (result.DaysOnMarket > 60)
            strengths.Add($"Listed {result.DaysOnMarket} days — extended time on market favors buyers");
        if (boat.BlueWaterRating is { OverallScore: > 0 } bwr)
        {
            var normalised = bwr.OverallScore > 10m ? bwr.OverallScore / 10m : bwr.OverallScore;
            if (normalised >= 8m)
                strengths.Add("Strong blue-water capability rating");
        }
        if (boat.Equipment is { Count: > 0 })
        {
            var notable = boat.Equipment
                .Where(e => !string.IsNullOrWhiteSpace(e)
                            && EquipmentValueMap.Keys.Any(k => e.Contains(k, StringComparison.OrdinalIgnoreCase)))
                .Take(4)
                .ToList();
            if (notable.Count > 0)
                strengths.Add($"Well-equipped: {string.Join(", ", notable)}");
        }
        if (result.DealScore >= DealScoreThresholds.GreatDealMin)
            strengths.Add($"Scores {result.DealScore:0}/100 on our deal model");

        // Concerns — risks worth flagging.
        var concerns = result.Concerns;
        if (result.PriceVsMarket >= 5m)
            concerns.Add($"Priced {result.PriceVsMarket:0.#}% above the segment's average $/ft");
        if (age is > 30)
            concerns.Add($"Older hull ({age} years) — budget for a thorough systems survey");
        if (result.PricePerFoot > 15000m)
            concerns.Add($"Premium ${result.PricePerFoot:N0}/ft relative to comparable boats");
        if (result.PriceChangePercent > 10m)
            concerns.Add($"Asking price has risen {result.PriceChangePercent:0.#}% since first listed");
        if (result.DaysOnMarket is >= 0 and < 14)
            concerns.Add("Freshly listed — limited price history to gauge negotiation room");
        if (segment is null || segment.ActiveListingCount == 0)
            concerns.Add("Limited comparable-listing data for this make/model segment");
        if (result.DealScore < DealScoreThresholds.GoodDealMin)
            concerns.Add($"Deal score of {result.DealScore:0} is below our good-deal threshold");

        // One-line recommendation keyed on score + leverage.
        var leverage = result.HasRecentPriceReduction || result.DaysOnMarket > 60;
        result.Recommendation = result.DealScore switch
        {
            >= DealScoreThresholds.GreatDealMin =>
                "Strong opportunity — schedule a survey and sea trial promptly before it moves."
                + (leverage ? " Recent pricing signals leave room to negotiate." : ""),
            >= DealScoreThresholds.GoodDealMin =>
                "Reasonable deal with trade-offs — compare against similar listings and confirm condition before making an offer."
                + (leverage ? " There is likely negotiation room." : ""),
            _ =>
                "Proceed carefully — the metrics flag concerns; verify condition, maintenance history, and comparable pricing before pursuing.",
        };
    }

    /// <inheritdoc />
    public async Task PopulateNarrativeAsync(
        BoatListing boat,
        DealAnalysisResult result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(boat);
        ArgumentNullException.ThrowIfNull(result);

        // In the E2E stack the deals page fires N batches of 5 round-trips ×
        // 30s LLM timeout = minutes of dead wait per scenario, which blew past
        // the test's 15s deal-card wait. Fallback analysis renders identically
        // from the boat metrics we already have, so cards still pass UI
        // assertions. In-process unit tests mock the LLM and exercise the real
        // path, so we narrow this skip to E2E only (see
        // HostEnvironmentExtensions docs on per-env gates).
        if (_environment.IsEnvironment("E2E"))
        {
            result.Analysis = GenerateFallbackAnalysis(boat, result);
            return;
        }

        try
        {
            var prompt = BuildDealAnalysisPrompt(boat, result);

            // Use CancellationTokenSource with 30-second timeout for proper cancellation
            // This cancels the underlying HTTP request instead of leaving it running as fire-and-forget
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(30));
            result.Analysis = await _llmEngine.GenerateTextAsync(prompt, maxTokens: 800, temperature: 0.3f, cancellationToken: cts.Token);
            _logger.LogInformation("Generated AI deal analysis for boat {BoatId}", boat.Id);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("LLM analysis timed out after 30 seconds for boat {BoatId}, using fallback analysis", boat.Id);
            result.Analysis = GenerateFallbackAnalysis(boat, result);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to generate AI analysis for boat {BoatId}, using fallback", boat.Id);
            result.Analysis = GenerateFallbackAnalysis(boat, result);
        }
    }

    private string BuildDealAnalysisPrompt(BoatListing boat, DealAnalysisResult result)
    {
        var age = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : (int?)null;
        var pricePerFootInfo = result.PricePerFoot > 0
            ? $"Price per foot: ${result.PricePerFoot:N0}"
            : "Price per foot: N/A";
        var marketComparisonInfo = result.PriceVsMarket != 0
            ? $"Price vs market average: {result.PriceVsMarket:+0.0;-0.0}%"
            : "Market comparison: N/A";
        var yearDisplay = boat.Year.HasValue ? boat.Year.Value.ToString() : "Unknown Year";
        var ageDisplay = age.HasValue ? $"{age.Value} years" : "Unknown";

        return $@"Analyze this sailboat deal and provide comprehensive buyer insights:

BOAT DETAILS:
- {yearDisplay} {boat.Make} {boat.Model}
- Price: ${boat.Price:N0}
- Length: {boat.LengthOverall}ft
- Age: {ageDisplay}
- Location: {boat.City}, {boat.State}

DEAL METRICS:
- Deal Score: {result.DealScore}/100
- {pricePerFootInfo}
- {marketComparisonInfo}
{(result.HasRecentPriceReduction ? "- Recent price reduction detected" : "")}
{(result.PriceChangePercent != 0 ? $"- Price change: {result.PriceChangePercent:+0.0;-0.0}%" : "")}

{(!string.IsNullOrEmpty(boat.Description) ? $"DESCRIPTION:\n{boat.Description.Substring(0, Math.Min(500, boat.Description.Length))}" : "")}

Provide detailed analysis covering:
1. Value Assessment: Is this boat priced fairly? Good deal or overpriced?
2. Key Strengths: What makes this boat attractive?
3. Potential Concerns: Age, pricing, or market factors to consider
4. Market Position: How does it compare to similar boats?
5. Recommendation: Should a buyer pursue this opportunity? Under what conditions?

Format as clear, actionable insights for a serious buyer making a purchasing decision.";
    }

    private string GenerateFallbackAnalysis(BoatListing boat, DealAnalysisResult result)
    {
        var age = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : (int?)null;
        var yearDisplay = boat.Year.HasValue ? boat.Year.Value.ToString() : "Unknown Year";
        var analysis = $"Deal Analysis for {yearDisplay} {boat.Make} {boat.Model}:\n\n";

        // Value assessment based on deal score
        if (result.DealScore >= 75)
        {
            analysis += "Strong Deal: This boat scores well on our deal analysis metrics. ";
        }
        else if (result.DealScore >= DealScoreThresholds.GoodDealMin)
        {
            analysis += "Fair Deal: This boat presents a reasonable opportunity with some trade-offs. ";
        }
        else
        {
            analysis += "Proceed Carefully: Deal score indicates potential concerns worth investigating. ";
        }

        // Price analysis
        if (result.PricePerFoot > 0 && result.PricePerFoot < 5000)
        {
            analysis += $"The price per foot of ${result.PricePerFoot:N0} is very competitive. ";
        }
        else if (result.PricePerFoot > 15000)
        {
            analysis += $"At ${result.PricePerFoot:N0} per foot, this is premium pricing. ";
        }

        // Age considerations - only apply if year is known
        if (age.HasValue && age.Value < 10)
        {
            analysis += "As a relatively modern boat, it should have current systems and less deferred maintenance. ";
        }
        else if (age.HasValue && age.Value > 30)
        {
            analysis += "Given the boat's age, carefully inspect all systems and budget for potential upgrades. ";
        }

        // Price trends
        if (result.HasRecentPriceReduction)
        {
            analysis += "The recent price reduction suggests motivated seller and negotiation potential. ";
        }

        analysis += "\n\nRecommendation: ";
        if (result.DealScore >= DealScoreThresholds.GreatDealMin)
        {
            analysis += "This appears to be a solid opportunity worth serious consideration. Schedule a survey and sea trial.";
        }
        else
        {
            analysis += "Review comparable boats and ensure this meets your specific needs before proceeding.";
        }

        return analysis;
    }
}
