using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Market;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Services.Market;

namespace SailNexus.Services.Recommendations;

/// <summary>
/// Deterministic SWOT builder. Rules fire only when their inputs are
/// present; each list is capped at <see cref="MaxItemsPerCategory"/>.
/// Segment lookups go through <see cref="MarketSegmentKey"/> and the
/// <c>MarketTrends</c> table so analysis stays consistent with the rest
/// of the market intelligence stack.
/// </summary>
public sealed class SwotBuilder : ISwotBuilder
{
    private const int MaxItemsPerCategory = 5;
    private const int OffshoreStateAgeThreshold = 25;
    // Boat-age bands.
    private const int ModernVesselMaxAge = 10;
    private const int VintageVesselMinAge = 30;
    // Engine wear threshold for the "high engine hours" weakness.
    private const int HighEngineHoursThreshold = 3000;
    // Days-on-market band for the "stale listing" weakness.
    private const int LongDaysOnMarketThreshold = 180;
    // Blue-water rating bands (0-10 scale).
    private const decimal StrongOffshoreRating = 8m;
    private const decimal LimitedOffshoreRating = 5m;
    // Segment-pricing deltas vs. AveragePricePerFoot.
    private const decimal BelowSegmentPriceFactor = 0.9m;   // priced < 90% of segment median = strength
    private const decimal AboveSegmentPriceFactor = 1.15m;  // priced > 115% of segment median = weakness
    // Inquiry-volume multiplier vs. segment baseline that signals "strong interest".
    private const double StrongInterestMultiplier = 1.5;
    private const int RecentInquiryWindowDays = 30;
    // Off-season months (northern hemisphere shoulders + winter).
    private static readonly HashSet<int> OffSeasonMonths = new() { 10, 11, 12, 1, 2, 3 };
    // Trend bands (percent or score).
    private const decimal TrendingDownPctThreshold = -3m;
    private const decimal SegmentDepreciatingPctThreshold = -5m;
    private const decimal SoftDemandUpperBound = 40m;
    private const decimal IlliquidVelocityUpperBound = 0.05m;
    // Recent-price-drop detection (used by DetectRecentPriceDrop).
    private const int RecentDropLookbackDays = 60;
    private const decimal RecentDropPctThreshold = 5m;
    // Stale price-data threshold.
    private const int StalePriceDataDays = 90;

    private static readonly HashSet<string> HurricaneZoneStates = new(StringComparer.OrdinalIgnoreCase)
    {
        "FL", "NC", "SC", "LA", "TX"
    };

    private static readonly string[] EquipmentHighlights =
    {
        "solar", "watermaker", "radar", "autopilot", "chartplotter"
    };

    private readonly SailboatNexusContext _context;
    private readonly ILogger<SwotBuilder> _logger;

    public SwotBuilder(SailboatNexusContext context, ILogger<SwotBuilder> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<SwotAnalysis> BuildAsync(BoatListing boat, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(boat);

        var now = DateTime.UtcNow;
        var currentYear = now.Year;
        var age = boat.Year.HasValue ? currentYear - boat.Year.Value : (int?)null;
        var pricePerFoot = boat.LengthOverall > 0 && boat.Price > 0
            ? boat.Price / boat.LengthOverall.Value
            : (decimal?)null;
        var dom = (int)Math.Round((now - boat.FirstSeenDate).TotalDays);

        var trend = await LookupSegmentTrendAsync(boat, ct);
        var segmentInquiryAvg = await LookupSegmentInquiryAverageAsync(boat, ct);
        var inquiriesLast30d = await CountRecentInquiriesAsync(boat.Id, now.AddDays(-RecentInquiryWindowDays), ct);
        var priceHistory = await LoadPriceHistoryAsync(boat.Id, ct);

        var strengths = new List<string>();
        var weaknesses = new List<string>();
        var opportunities = new List<string>();
        var threats = new List<string>();

        // ===== STRENGTHS =====
        if (age.HasValue && age.Value < ModernVesselMaxAge && boat.Year.HasValue)
        {
            strengths.Add($"Modern vessel — {boat.Year.Value}");
        }

        if (boat.BlueWaterRating?.OverallScore is decimal bwScore && bwScore >= StrongOffshoreRating)
        {
            strengths.Add($"Strong offshore rating ({FormatScore(bwScore)}/10)");
        }

        if (pricePerFoot.HasValue && trend is { AveragePricePerFoot: > 0 })
        {
            var medianPpf = trend.AveragePricePerFoot;
            if (pricePerFoot.Value < medianPpf * BelowSegmentPriceFactor)
            {
                var pct = (int)Math.Round((1m - pricePerFoot.Value / medianPpf) * 100m);
                strengths.Add($"Priced {pct}% below segment median");
            }
        }

        if (segmentInquiryAvg.HasValue && segmentInquiryAvg.Value > 0
            && inquiriesLast30d > segmentInquiryAvg.Value * StrongInterestMultiplier)
        {
            strengths.Add($"{inquiriesLast30d} recent inquiries — strong interest");
        }

        var equipmentMatches = MatchEquipmentHighlights(boat.Equipment, boat.Electronics);
        if (equipmentMatches.Count > 0)
        {
            strengths.Add($"Well-equipped: {string.Join(", ", equipmentMatches)}");
        }

        if (boat.Boat is { CurrentMarketValueLow: { } low, CurrentMarketValueHigh: { } high }
            && boat.Price > 0 && boat.Price >= low && boat.Price <= high)
        {
            strengths.Add("Price within known market range");
        }

        // ===== WEAKNESSES =====
        if (age.HasValue && age.Value > VintageVesselMinAge)
        {
            weaknesses.Add($"Vintage vessel ({age.Value}y) — expect ongoing maintenance");
        }

        if (boat.EngineHours.HasValue && boat.EngineHours.Value > HighEngineHoursThreshold)
        {
            weaknesses.Add($"High engine hours ({boat.EngineHours.Value:N0})");
        }

        if (pricePerFoot.HasValue && trend is { AveragePricePerFoot: > 0 }
            && pricePerFoot.Value > trend.AveragePricePerFoot * AboveSegmentPriceFactor)
        {
            var pct = (int)Math.Round((pricePerFoot.Value / trend.AveragePricePerFoot - 1m) * 100m);
            weaknesses.Add($"Priced {pct}% above segment median");
        }

        if (dom > LongDaysOnMarketThreshold)
        {
            weaknesses.Add($"On market {dom}d — possible pricing concerns");
        }

        if (boat.BlueWaterRating?.OverallScore is decimal bwLow && bwLow < LimitedOffshoreRating)
        {
            weaknesses.Add($"Limited offshore capability ({FormatScore(bwLow)}/10)");
        }

        if (string.IsNullOrWhiteSpace(boat.HIN))
        {
            weaknesses.Add("No HIN — verify provenance");
        }

        // ===== OPPORTUNITIES =====
        if (OffSeasonMonths.Contains(now.Month))
        {
            opportunities.Add("Off-season — stronger negotiation position");
        }

        if (trend is not null && trend.PriceChangePercent < TrendingDownPctThreshold)
        {
            var pct = (int)Math.Round(Math.Abs(trend.PriceChangePercent));
            opportunities.Add($"Segment trending down {pct}% — motivated sellers likely");
        }

        var recentDrop = DetectRecentPriceDrop(priceHistory, now, RecentDropLookbackDays, RecentDropPctThreshold);
        if (recentDrop is { } drop)
        {
            opportunities.Add($"Recent price reduction of ${drop:N0}");
        }

        if (trend is not null && trend.DemandScore < SoftDemandUpperBound && trend.DemandScore > 0m)
        {
            opportunities.Add("Soft demand — room to negotiate");
        }

        // ===== THREATS =====
        if (age.HasValue && age.Value > OffshoreStateAgeThreshold
            && !string.IsNullOrWhiteSpace(boat.State)
            && HurricaneZoneStates.Contains(boat.State))
        {
            threats.Add("Hurricane-zone older vessel — insurance costs");
        }

        if (trend is not null && trend.PriceChangePercent < SegmentDepreciatingPctThreshold)
        {
            var pct = (int)Math.Round(Math.Abs(trend.PriceChangePercent));
            threats.Add($"Segment depreciating {pct}% YoY");
        }

        var latestPriceEntry = priceHistory.Count > 0
            ? priceHistory.Max(p => p.RecordedDate)
            : (DateTime?)null;
        if (latestPriceEntry.HasValue && (now - latestPriceEntry.Value).TotalDays > StalePriceDataDays)
        {
            threats.Add("Stale price data — verify current listing");
        }

        if (trend is not null && trend.InventoryVelocity < IlliquidVelocityUpperBound && trend.InventoryVelocity > 0m)
        {
            threats.Add("Illiquid segment — resale may take time");
        }

        return new SwotAnalysis
        {
            Strengths = Cap(strengths),
            Weaknesses = Cap(weaknesses),
            Opportunities = Cap(opportunities),
            Threats = Cap(threats)
        };
    }

    private async Task<MarketTrend?> LookupSegmentTrendAsync(BoatListing boat, CancellationToken ct)
    {
        var key = ComputeSegmentKey(boat);

        try
        {
            return await _context.MarketTrends
                .AsNoTracking()
                .Where(t => t.SegmentKey == key && t.PeriodType == "Rolling90d")
                .OrderByDescending(t => t.TrendDate)
                .FirstOrDefaultAsync(ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "SWOT segment trend lookup failed for boat {BoatId} (segment {Segment})",
                boat.Id, key);
            return null;
        }
    }

    private async Task<double?> LookupSegmentInquiryAverageAsync(BoatListing boat, CancellationToken ct)
    {
        var make = boat.EffectiveMake;
        if (string.IsNullOrWhiteSpace(make) || make == "Unknown")
            return null;

        var since = DateTime.UtcNow.AddDays(-30);

        try
        {
            // Average inquiries-per-listing across the same make in the last 30 days.
            // Used as the segment baseline for the "recent interest" strength rule.
            var stats = await _context.BoatListings
                .AsNoTracking()
                .Where(b => b.IsActive && !b.IsDeleted
                    && (b.Boat != null ? b.Boat.Make == make : b.Make == make))
                .Select(b => new
                {
                    InquiryCount = _context.BrokerInquiries.Count(i =>
                        i.BoatListingId == b.Id && i.SentDate >= since)
                })
                .ToListAsync(ct);

            if (stats.Count == 0) return null;
            return stats.Average(s => (double)s.InquiryCount);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "SWOT segment inquiry average lookup failed for boat {BoatId}", boat.Id);
            return null;
        }
    }

    private async Task<int> CountRecentInquiriesAsync(int boatListingId, DateTime since, CancellationToken ct)
    {
        try
        {
            return await _context.BrokerInquiries
                .AsNoTracking()
                .CountAsync(i => i.BoatListingId == boatListingId && i.SentDate >= since, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "SWOT recent inquiry count failed for boat {BoatId}", boatListingId);
            return 0;
        }
    }

    private async Task<List<PriceHistory>> LoadPriceHistoryAsync(int boatListingId, CancellationToken ct)
    {
        try
        {
            return await _context.Set<PriceHistory>()
                .AsNoTracking()
                .Where(p => p.BoatListingId == boatListingId)
                .OrderBy(p => p.RecordedDate)
                .ToListAsync(ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "SWOT price history lookup failed for boat {BoatId}", boatListingId);
            return new List<PriceHistory>();
        }
    }

    private static decimal? DetectRecentPriceDrop(
        IReadOnlyList<PriceHistory> history,
        DateTime now,
        int lookbackDays,
        decimal dropThresholdPct)
    {
        if (history.Count < 2) return null;

        var cutoff = now.AddDays(-lookbackDays);
        var recent = history.Where(p => p.RecordedDate >= cutoff).ToList();
        if (recent.Count == 0) return null;

        // Use the last entry before the window as the "before" baseline if available;
        // otherwise fall back to the first entry inside the window.
        var pre = history
            .Where(p => p.RecordedDate < cutoff)
            .OrderByDescending(p => p.RecordedDate)
            .FirstOrDefault();

        var first = pre ?? recent.MinBy(p => p.RecordedDate)!;
        var last = recent.MaxBy(p => p.RecordedDate)!;

        if (first.Price <= 0) return null;
        var dropPct = (first.Price - last.Price) / first.Price * 100m;
        if (dropPct < dropThresholdPct) return null;

        return first.Price - last.Price;
    }

    private static List<string> MatchEquipmentHighlights(List<string>? equipment, List<string>? electronics)
    {
        var combined = (equipment ?? [])
            .Concat(electronics ?? [])
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim())
            .ToList();

        if (combined.Count == 0) return [];

        var matched = new List<string>();
        foreach (var highlight in EquipmentHighlights)
        {
            var hit = combined.FirstOrDefault(e =>
                e.Contains(highlight, StringComparison.OrdinalIgnoreCase));
            if (hit is not null) matched.Add(hit);
        }
        return matched;
    }

    private static string ComputeSegmentKey(BoatListing boat)
    {
        var locations = new List<string>();
        var region = boat.GeographicRegion?.Name ?? boat.State ?? boat.Country;
        if (!string.IsNullOrWhiteSpace(region)) locations.Add(region);

        var query = new MarketQuery(
            MinPrice: null,
            MaxPrice: null,
            MinLengthFt: null,
            MaxLengthFt: null,
            Make: boat.EffectiveMake == "Unknown" ? null : boat.EffectiveMake,
            Model: boat.EffectiveModel == "Unknown" ? null : boat.EffectiveModel,
            Locations: locations,
            TopCount: 0);

        return MarketSegmentKey.Compute(query);
    }

    private static List<string> Cap(List<string> items)
        => items.Count <= MaxItemsPerCategory
            ? items
            : items.GetRange(0, MaxItemsPerCategory);

    private static string FormatScore(decimal score)
        => score.ToString("0.#", CultureInfo.InvariantCulture);
}
