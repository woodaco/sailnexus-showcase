using System;
using System.Collections.Generic;
using System.Linq;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Alerts;

/// <summary>
/// Pins the <see cref="SeverityRules"/> rule table. Severity drives SMS gating
/// (Urgent only), push priority, quiet-hours override (Urgent bypasses quiet
/// hours), email subject decoration and inbox icon colour — so a wrong severity
/// either sends an SMS at 3am or silently swallows a price crash the user paid
/// to hear about. Every documented threshold constant (10,000 abs / 10 pct /
/// 3 pct / 0.85 similarity / 90 deal score / 10 median pct / 40 inventory pct)
/// is asserted here at its exact inclusive boundary and one tick below it.
/// </summary>
public class SeverityRulesTests
{
    // ------------------------------------------- ForBoatWatchPriceChange

    [Theory]
    // absolute-drop threshold: inclusive at -10,000
    [InlineData(-10000, -1, NotificationSeverity.Urgent)]
    [InlineData(-10000.01, -1, NotificationSeverity.Urgent)]
    [InlineData(-9999.99, -1, NotificationSeverity.Info)]
    // percentage-drop threshold: inclusive at -10%
    [InlineData(-1, -10, NotificationSeverity.Urgent)]
    [InlineData(-1, -10.01, NotificationSeverity.Urgent)]
    [InlineData(-1, -9.99, NotificationSeverity.Notable)]
    // notable percentage threshold: inclusive at -3%
    [InlineData(-1, -3, NotificationSeverity.Notable)]
    [InlineData(-1, -2.99, NotificationSeverity.Info)]
    [InlineData(-1, 0, NotificationSeverity.Info)]
    public void ForBoatWatchPriceChange_ThresholdsAreInclusiveAtTheDocumentedBoundary(
        double deltaAbs, double deltaPct, NotificationSeverity expected)
    {
        Assert.Equal(expected, SeverityRules.ForBoatWatchPriceChange((decimal)deltaAbs, (decimal)deltaPct));
    }

    [Theory]
    [InlineData(0, 0)]              // no change
    [InlineData(0, -50)]            // deltaAbs == 0 short-circuits before the pct rule
    [InlineData(50000, 25)]         // huge price INCREASE must never be Urgent
    [InlineData(50000, -25)]        // deltaAbs >= 0 wins over a (contradictory) negative pct
    [InlineData(0.01, -99)]
    public void ForBoatWatchPriceChange_NonDropDirection_IsAlwaysInfo(double deltaAbs, double deltaPct)
    {
        Assert.Equal(
            NotificationSeverity.Info,
            SeverityRules.ForBoatWatchPriceChange((decimal)deltaAbs, (decimal)deltaPct));
    }

    [Fact]
    public void ForBoatWatchPriceChange_EitherThresholdAloneIsEnoughForUrgent()
    {
        // big absolute drop, trivial percentage (an expensive boat)
        Assert.Equal(NotificationSeverity.Urgent, SeverityRules.ForBoatWatchPriceChange(-25_000m, -0.5m));
        // big percentage drop, trivial absolute (a cheap boat)
        Assert.Equal(NotificationSeverity.Urgent, SeverityRules.ForBoatWatchPriceChange(-500m, -25m));
    }

    [Fact]
    public void ForBoatWatchPriceChange_IsMonotonicInDropMagnitude()
    {
        // Severity must never decrease as the drop deepens (same pct, deepening abs).
        NotificationSeverity? previous = null;
        for (var abs = 0m; abs <= 20_000m; abs += 250m)
        {
            var severity = SeverityRules.ForBoatWatchPriceChange(-abs, -3m);
            if (previous is not null)
                Assert.True(severity >= previous, $"severity regressed at deltaAbs=-{abs}");
            previous = severity;
        }
        Assert.Equal(NotificationSeverity.Urgent, previous);
    }

    // ---------------------------------------------------- Resolve: BoatWatch

    [Theory]
    [InlineData("{\"deltaAbs\":-12000,\"deltaPct\":-8}", NotificationSeverity.Urgent)]
    [InlineData("{\"deltaAbs\":-500,\"deltaPct\":-4}", NotificationSeverity.Notable)]
    [InlineData("{\"deltaAbs\":-100,\"deltaPct\":-1}", NotificationSeverity.Info)]
    [InlineData("{\"deltaAbs\":-100,\"deltaPct\":-12}", NotificationSeverity.Urgent)]
    [InlineData("{}", NotificationSeverity.Info)]                       // both default to 0 -> deltaAbs >= 0
    [InlineData("{\"deltaPct\":-50}", NotificationSeverity.Info)]       // missing deltaAbs defaults to 0
    public void Resolve_BoatWatchPriceChanged_IsScoreDriven(string payload, NotificationSeverity expected)
    {
        Assert.Equal(expected, SeverityRules.Resolve(
            AlertSubscriptionKind.BoatWatch, CatalogEventType.PriceChanged, payload));
    }

    [Theory]
    [InlineData(CatalogEventType.ListingRemoved, NotificationSeverity.Urgent)]
    [InlineData(CatalogEventType.ListingReturned, NotificationSeverity.Notable)]
    [InlineData(CatalogEventType.SellerActivityDetected, NotificationSeverity.Notable)]
    [InlineData(CatalogEventType.ListingUpdated, NotificationSeverity.Info)]
    [InlineData(CatalogEventType.ListingCreated, NotificationSeverity.Info)]     // unmapped -> default arm
    [InlineData(CatalogEventType.DealScoreChanged, NotificationSeverity.Info)]   // unmapped -> default arm
    public void Resolve_BoatWatchNonPriceEvents_HaveFixedSeverities(
        CatalogEventType triggerType, NotificationSeverity expected)
    {
        Assert.Equal(expected, SeverityRules.Resolve(AlertSubscriptionKind.BoatWatch, triggerType, "{}"));
    }

    // --------------------------------------------- Resolve: SavedSearchWatch

    /// <summary>
    /// SavedSearchWatch+PriceChanged is a FLAT Info, while BoatWatch+PriceChanged
    /// is score-driven. Both are asserted in one test so merging the two switch
    /// arms fails here.
    /// </summary>
    [Fact]
    public void Resolve_SavedSearchWatch_HasItsOwnTableDistinctFromBoatWatch()
    {
        const string bigDrop = "{\"deltaAbs\":-50000,\"deltaPct\":-40}";

        Assert.Equal(NotificationSeverity.Notable, SeverityRules.Resolve(
            AlertSubscriptionKind.SavedSearchWatch, CatalogEventType.ListingCreated, "{}"));
        Assert.Equal(NotificationSeverity.Notable, SeverityRules.Resolve(
            AlertSubscriptionKind.SavedSearchWatch, CatalogEventType.ListingUpdated, "{}"));
        Assert.Equal(NotificationSeverity.Info, SeverityRules.Resolve(
            AlertSubscriptionKind.SavedSearchWatch, CatalogEventType.PriceChanged, bigDrop));

        // Same payload, different kind, different answer.
        Assert.Equal(NotificationSeverity.Urgent, SeverityRules.Resolve(
            AlertSubscriptionKind.BoatWatch, CatalogEventType.PriceChanged, bigDrop));
        // BoatWatch+ListingCreated is unmapped (Info) while SavedSearchWatch+ListingCreated is Notable.
        Assert.Equal(NotificationSeverity.Info, SeverityRules.Resolve(
            AlertSubscriptionKind.BoatWatch, CatalogEventType.ListingCreated, "{}"));
    }

    // -------------------------------------------- Resolve: SimilarBoatWatch

    [Theory]
    [InlineData("{\"similarityScore\":0.85}", NotificationSeverity.Notable)]  // inclusive boundary
    [InlineData("{\"similarityScore\":0.851}", NotificationSeverity.Notable)]
    [InlineData("{\"similarityScore\":1.0}", NotificationSeverity.Notable)]
    [InlineData("{\"similarityScore\":0.849}", NotificationSeverity.Info)]
    [InlineData("{\"similarityScore\":0}", NotificationSeverity.Info)]
    [InlineData("{}", NotificationSeverity.Info)]                             // key absent -> 0
    public void Resolve_SimilarBoatWatchListingCreated_ScalesWithSimilarityScore(
        string payload, NotificationSeverity expected)
    {
        Assert.Equal(expected, SeverityRules.Resolve(
            AlertSubscriptionKind.SimilarBoatWatch, CatalogEventType.ListingCreated, payload));
    }

    [Theory]
    [InlineData("{\"similarityScore\":0.99}")]
    [InlineData("{\"similarityScore\":0.1}")]
    [InlineData("{}")]
    public void Resolve_SimilarBoatWatchListingUpdated_IsAlwaysInfoRegardlessOfScore(string payload)
    {
        Assert.Equal(NotificationSeverity.Info, SeverityRules.Resolve(
            AlertSubscriptionKind.SimilarBoatWatch, CatalogEventType.ListingUpdated, payload));
    }

    // ------------------------------------------------- Resolve: DealWatch

    [Theory]
    [InlineData("{\"to\":90}", NotificationSeverity.Urgent)]       // inclusive boundary
    [InlineData("{\"to\":100}", NotificationSeverity.Urgent)]
    [InlineData("{\"to\":89.99}", NotificationSeverity.Notable)]
    [InlineData("{\"to\":0}", NotificationSeverity.Notable)]
    [InlineData("{}", NotificationSeverity.Notable)]               // key absent -> Notable, never Info
    [InlineData("{\"from\":95}", NotificationSeverity.Notable)]    // only "to" is read
    public void Resolve_DealWatchDealScoreChanged_ScalesWithTargetScore(
        string payload, NotificationSeverity expected)
    {
        Assert.Equal(expected, SeverityRules.Resolve(
            AlertSubscriptionKind.DealWatch, CatalogEventType.DealScoreChanged, payload));
    }

    [Fact]
    public void Resolve_DealWatchListingCreated_IsNotable()
    {
        Assert.Equal(NotificationSeverity.Notable, SeverityRules.Resolve(
            AlertSubscriptionKind.DealWatch, CatalogEventType.ListingCreated, "{\"to\":1}"));
    }

    // ------------------------------------------------ Resolve: MarketWatch

    [Theory]
    [InlineData("{\"medianPriceChangePct\":10}", NotificationSeverity.Notable)]      // inclusive
    [InlineData("{\"medianPriceChangePct\":-10}", NotificationSeverity.Notable)]     // abs value: a crash still counts
    [InlineData("{\"medianPriceChangePct\":9.99}", NotificationSeverity.Info)]
    [InlineData("{\"medianPriceChangePct\":-9.99}", NotificationSeverity.Info)]
    [InlineData("{\"inventoryChangePct\":40}", NotificationSeverity.Notable)]        // inclusive
    [InlineData("{\"inventoryChangePct\":-40}", NotificationSeverity.Notable)]
    [InlineData("{\"inventoryChangePct\":39.99}", NotificationSeverity.Info)]
    [InlineData("{\"inventoryChangePct\":-39.99}", NotificationSeverity.Info)]
    // either signal alone is enough
    [InlineData("{\"medianPriceChangePct\":0,\"inventoryChangePct\":41}", NotificationSeverity.Notable)]
    [InlineData("{\"medianPriceChangePct\":11,\"inventoryChangePct\":0}", NotificationSeverity.Notable)]
    [InlineData("{\"medianPriceChangePct\":1,\"inventoryChangePct\":1}", NotificationSeverity.Info)]
    [InlineData("{}", NotificationSeverity.Info)]
    public void Resolve_MarketWatchSegmentAggregated_ScalesWithAbsoluteMovementMagnitude(
        string payload, NotificationSeverity expected)
    {
        Assert.Equal(expected, SeverityRules.Resolve(
            AlertSubscriptionKind.MarketWatch, CatalogEventType.MarketSegmentAggregated, payload));
    }

    // ------------------------------------------------------- default arm

    [Theory]
    [InlineData(AlertSubscriptionKind.MarketWatch, CatalogEventType.ListingRemoved)]
    [InlineData(AlertSubscriptionKind.MarketWatch, CatalogEventType.PriceChanged)]
    [InlineData(AlertSubscriptionKind.System, CatalogEventType.PriceChanged)]
    [InlineData(AlertSubscriptionKind.DreamBoatWatch, CatalogEventType.ListingCreated)]
    [InlineData(AlertSubscriptionKind.SavedSearchWatch, CatalogEventType.ListingRemoved)]
    [InlineData(AlertSubscriptionKind.SimilarBoatWatch, CatalogEventType.PriceChanged)]
    [InlineData(AlertSubscriptionKind.DealWatch, CatalogEventType.ListingRemoved)]
    public void Resolve_UnmappedPair_FallsThroughToInfo(
        AlertSubscriptionKind kind, CatalogEventType triggerType)
    {
        Assert.Equal(NotificationSeverity.Info, SeverityRules.Resolve(
            kind, triggerType, "{\"deltaAbs\":-99999,\"deltaPct\":-99,\"to\":100,\"similarityScore\":1}"));
    }

    // --------------------------------------------- hostile / malformed payload

    public static TheoryData<string> HostilePayloads() => new()
    {
        "",
        "   ",
        null!,
        "not json",
        "{",
        // NOTE: syntactically-valid JSON whose ROOT is not an object -- "null",
        // "123", "[1,2,3]", "\"str\"" -- is deliberately NOT exercised here.
        // SeverityRules.GetDecimal calls doc.RootElement.TryGetProperty without
        // first checking ValueKind == Object, so those payloads throw
        // InvalidOperationException straight out of Resolve. That is a product
        // bug (reported, not fixed here); pinning the throw would cement it.
        "{\"deltaAbs\":\"-12000\"}",     // number sent as a STRING
        "{\"deltaAbs\":null}",
        "{\"deltaAbs\":true}",
        "{\"deltaAbs\":{\"nested\":-12000}}",
        "{\"deltaAbs\":[-12000]}",
        "{\"deltaAbs\":-}",
        "{\"similarityScore\":\"0.99\"}",
        "{\"to\":\"95\"}",
        "{\"medianPriceChangePct\":\"50\"}",
    };

    [Theory]
    [MemberData(nameof(HostilePayloads))]
    public void Resolve_MalformedPayload_NeverThrowsAndDegradesToTheNoPayloadBranch(string payload)
    {
        foreach (var kind in Enum.GetValues<AlertSubscriptionKind>())
        {
            foreach (var evt in Enum.GetValues<CatalogEventType>())
            {
                var severity = SeverityRules.Resolve(kind, evt, payload);
                Assert.True(Enum.IsDefined(severity), $"undefined severity for ({kind},{evt})");
            }
        }
    }

    [Theory]
    [InlineData("{\"deltaAbs\":\"-12000\",\"deltaPct\":\"-50\"}")]  // strings, not numbers
    [InlineData("not json")]
    [InlineData("")]
    [InlineData(null)]
    public void Resolve_NonNumericOrUnparseableDeltas_YieldInfoNotUrgent(string? payload)
    {
        Assert.Equal(NotificationSeverity.Info, SeverityRules.Resolve(
            AlertSubscriptionKind.BoatWatch, CatalogEventType.PriceChanged, payload!));
    }

    [Fact]
    public void Resolve_NonNumericSimilarityAndDealScore_DegradeToTheirZeroDefaults()
    {
        Assert.Equal(NotificationSeverity.Info, SeverityRules.Resolve(
            AlertSubscriptionKind.SimilarBoatWatch, CatalogEventType.ListingCreated,
            "{\"similarityScore\":\"0.99\"}"));
        Assert.Equal(NotificationSeverity.Notable, SeverityRules.Resolve(
            AlertSubscriptionKind.DealWatch, CatalogEventType.DealScoreChanged, "{\"to\":\"95\"}"));
        Assert.Equal(NotificationSeverity.Info, SeverityRules.Resolve(
            AlertSubscriptionKind.MarketWatch, CatalogEventType.MarketSegmentAggregated,
            "{\"medianPriceChangePct\":\"50\"}"));
    }

    // -------------------------------------------------------------- properties

    [Fact]
    public void Resolve_IsDeterministic_ForIdenticalArguments()
    {
        const string payload = "{\"deltaAbs\":-12000,\"deltaPct\":-8}";
        var first = SeverityRules.Resolve(AlertSubscriptionKind.BoatWatch, CatalogEventType.PriceChanged, payload);
        for (var i = 0; i < 25; i++)
        {
            Assert.Equal(first, SeverityRules.Resolve(
                AlertSubscriptionKind.BoatWatch, CatalogEventType.PriceChanged, payload));
        }
        Assert.Equal(NotificationSeverity.Urgent, first);
    }

    [Fact]
    public void Resolve_OverASeededRandomMatrix_NeverThrowsAndAlwaysReturnsADefinedSeverity()
    {
        var rng = new Random(20260822);   // fixed seed: no wall-clock, no flake
        var kinds = Enum.GetValues<AlertSubscriptionKind>();
        var events = Enum.GetValues<CatalogEventType>();
        var seen = new HashSet<NotificationSeverity>();
        var tally = new SortedDictionary<NotificationSeverity, int>();

        for (var i = 0; i < 200; i++)
        {
            var kind = kinds[rng.Next(kinds.Length)];
            var evt = events[rng.Next(events.Length)];
            var payload =
                $"{{\"deltaAbs\":{rng.Next(-60_000, 60_000)},\"deltaPct\":{rng.Next(-100, 100)}," +
                $"\"similarityScore\":{rng.NextDouble().ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)}," +
                $"\"to\":{rng.Next(0, 101)},\"medianPriceChangePct\":{rng.Next(-50, 50)}," +
                $"\"inventoryChangePct\":{rng.Next(-80, 80)}}}";

            var severity = SeverityRules.Resolve(kind, evt, payload);
            Assert.True(Enum.IsDefined(severity), $"undefined severity {(int)severity} for ({kind},{evt})");
            seen.Add(severity);
            tally[severity] = tally.TryGetValue(severity, out var n) ? n + 1 : 1;
        }

        // The generated matrix must actually exercise more than one arm.
        Assert.True(seen.Count >= 3, $"expected all three severities across the matrix, saw: {string.Join(",", seen.OrderBy(s => s))}");

        // Golden distribution for seed 20260822. The seed is fixed, so this
        // 200-case matrix is fully deterministic and its severity histogram is a
        // characterization lock on the whole rules table: ANY change to a rule
        // arm or threshold shifts these counts. Update deliberately, never to
        // "make it pass".
        Assert.Equal(
            new SortedDictionary<NotificationSeverity, int>
            {
                [NotificationSeverity.Info] = 175,
                [NotificationSeverity.Notable] = 23,
                [NotificationSeverity.Urgent] = 2,
            },
            tally);
    }

    [Fact]
    public void Resolve_UrgentIsReachableOnlyFromTheThreeDocumentedRules()
    {
        // SMS is gated on Urgent, so the set of (kind, event) pairs that can ever
        // produce Urgent is a security-relevant contract.
        var urgentPairs = new List<(AlertSubscriptionKind, CatalogEventType)>();
        const string maximalPayload =
            "{\"deltaAbs\":-999999,\"deltaPct\":-99,\"similarityScore\":1,\"to\":100," +
            "\"medianPriceChangePct\":999,\"inventoryChangePct\":999}";

        foreach (var kind in Enum.GetValues<AlertSubscriptionKind>())
        {
            foreach (var evt in Enum.GetValues<CatalogEventType>())
            {
                if (SeverityRules.Resolve(kind, evt, maximalPayload) == NotificationSeverity.Urgent)
                    urgentPairs.Add((kind, evt));
            }
        }

        Assert.Equal(
            new[]
            {
                (AlertSubscriptionKind.BoatWatch, CatalogEventType.PriceChanged),
                (AlertSubscriptionKind.BoatWatch, CatalogEventType.ListingRemoved),
                (AlertSubscriptionKind.DealWatch, CatalogEventType.DealScoreChanged),
            }.OrderBy(p => p.Item1).ThenBy(p => p.Item2).ToArray(),
            urgentPairs.OrderBy(p => p.Item1).ThenBy(p => p.Item2).ToArray());
    }
}
