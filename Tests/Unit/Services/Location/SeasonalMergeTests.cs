using FluentAssertions;
using SailNexus.Models.Enums;
using SailNexus.Services.Location;
using Xunit;

// Re-declare the file-scoped tuple alias so the test file shares the
// shape used inside SeasonalInsightsService.cs. If the
// production alias drifts, this declaration drifts with it (compile
// error or value mismatch surfaces here first).
using SeasonalPattern = (decimal DemandMultiplier, decimal PriceVariance, int InventoryLevel, decimal DaysOnMarket);

namespace SailNexus.Tests.Unit.Services.Location;

/// <summary>
/// Regression tests for `SeasonalInsightsService.MergeHistoricalIntoSeasonalPatterns`.
/// Pins the W1C P1-3 fix (commit 273de884) — the named-tuple alias must
/// preserve DemandMultiplier / PriceVariance / InventoryLevel /
/// DaysOnMarket through the merge so consumers reading by name don't
/// silently get the wrong column.
/// </summary>
public class SeasonalMergeTests
{
    private static Dictionary<Season, SeasonalPattern> Defaults() => new()
    {
        [Season.Spring] = (DemandMultiplier: 1.10m, PriceVariance: 0.02m, InventoryLevel: 100, DaysOnMarket: 30m),
        [Season.Summer] = (DemandMultiplier: 1.40m, PriceVariance: 0.05m, InventoryLevel: 150, DaysOnMarket: 25m),
        [Season.Fall]   = (DemandMultiplier: 0.90m, PriceVariance: -0.01m, InventoryLevel: 80, DaysOnMarket: 35m),
        [Season.Winter] = (DemandMultiplier: 0.60m, PriceVariance: -0.06m, InventoryLevel: 60, DaysOnMarket: 45m),
    };

    private static SeasonalInsightsService.HistoricalSeasonalAggregate Agg(
        Season season, int count, decimal avgPrice, decimal medianDays) =>
        new(season, count, avgPrice, medianDays);

    [Fact]
    public void Empty_history_returns_input_unchanged()
    {
        var defaults = Defaults();
        var history = new Dictionary<Season, SeasonalInsightsService.HistoricalSeasonalAggregate>();

        var merged = SeasonalInsightsService.MergeHistoricalIntoSeasonalPatterns(defaults, history);

        merged.Should().BeEquivalentTo(defaults);
    }

    [Fact]
    public void Zero_total_listings_returns_input_unchanged()
    {
        var defaults = Defaults();
        // Even with non-empty history, 0 total listings short-circuits.
        var history = new Dictionary<Season, SeasonalInsightsService.HistoricalSeasonalAggregate>
        {
            [Season.Spring] = Agg(Season.Spring, 0, 50000m, 30m),
        };

        var merged = SeasonalInsightsService.MergeHistoricalIntoSeasonalPatterns(defaults, history);

        merged.Should().BeEquivalentTo(defaults);
    }

    [Fact]
    public void Below_min_sample_threshold_keeps_default_for_that_season()
    {
        var defaults = Defaults();
        // MinSamplesPerSeasonForOverride = 5; pass 4.
        var history = new Dictionary<Season, SeasonalInsightsService.HistoricalSeasonalAggregate>
        {
            [Season.Spring] = Agg(Season.Spring, 4, 999_999m, 99m),
            [Season.Summer] = Agg(Season.Summer, 100, 80_000m, 22m),
        };

        var merged = SeasonalInsightsService.MergeHistoricalIntoSeasonalPatterns(defaults, history);

        // Spring (under threshold) keeps default
        merged[Season.Spring].Should().Be(defaults[Season.Spring]);
        // Summer (over threshold) was overridden — DaysOnMarket reflects the historical median
        merged[Season.Summer].DaysOnMarket.Should().Be(22m);
    }

    [Fact]
    public void Override_writes_named_fields_in_correct_slots()
    {
        // This is the canonical regression check for W1C P1-3.
        // If the merge ever writes (PriceVariance, DemandMultiplier, ...) by mistake
        // because the tuple alias reverted to a positional tuple, this test fails.
        var defaults = Defaults();
        var history = new Dictionary<Season, SeasonalInsightsService.HistoricalSeasonalAggregate>
        {
            // 200 of 200 total listings → demand share = 4.0
            [Season.Summer] = Agg(Season.Summer, 200, 100_000m, 18m),
        };

        var merged = SeasonalInsightsService.MergeHistoricalIntoSeasonalPatterns(defaults, history);

        var summer = merged[Season.Summer];
        // DemandMultiplier = (200/200) * 4 = 4.0
        summer.DemandMultiplier.Should().Be(4.0m);
        // PriceVariance = (avgPrice - yearAvgPrice) / yearAvgPrice. yearAvg = 100k, so 0.
        summer.PriceVariance.Should().Be(0m);
        // InventoryLevel passes the listing count through verbatim
        summer.InventoryLevel.Should().Be(200);
        // DaysOnMarket rounds to 1 decimal
        summer.DaysOnMarket.Should().Be(18m);
    }

    [Fact]
    public void PriceVariance_uses_year_weighted_average_as_pivot()
    {
        var defaults = Defaults();
        var history = new Dictionary<Season, SeasonalInsightsService.HistoricalSeasonalAggregate>
        {
            // 50 listings × $50k + 150 listings × $100k → yearAvg = (2.5M + 15M) / 200 = $87.5k
            [Season.Spring] = Agg(Season.Spring, 50, 50_000m, 30m),
            [Season.Summer] = Agg(Season.Summer, 150, 100_000m, 25m),
        };

        var merged = SeasonalInsightsService.MergeHistoricalIntoSeasonalPatterns(defaults, history);

        // Spring variance = (50000 - 87500) / 87500 = -0.4286 → rounded to 3
        merged[Season.Spring].PriceVariance.Should().Be(-0.429m);
        // Summer variance = (100000 - 87500) / 87500 = 0.1429 → rounded to 3
        merged[Season.Summer].PriceVariance.Should().Be(0.143m);
    }

    [Fact]
    public void Returned_dictionary_is_a_separate_instance_from_input()
    {
        var defaults = Defaults();
        var history = new Dictionary<Season, SeasonalInsightsService.HistoricalSeasonalAggregate>
        {
            [Season.Summer] = Agg(Season.Summer, 100, 80_000m, 22m),
        };

        var merged = SeasonalInsightsService.MergeHistoricalIntoSeasonalPatterns(defaults, history);

        merged.Should().NotBeSameAs(defaults);
        // Mutating the returned dict must not leak back into the input.
        merged[Season.Spring] = (DemandMultiplier: 99m, PriceVariance: 99m, InventoryLevel: 99, DaysOnMarket: 99m);
        defaults[Season.Spring].DemandMultiplier.Should().Be(1.10m);
    }
}
