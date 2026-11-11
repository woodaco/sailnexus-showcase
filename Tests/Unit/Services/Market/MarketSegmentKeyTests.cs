using System.Security.Cryptography;
using System.Text;
using SailNexus.DTOs.Market;
using SailNexus.Services.Market;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Market;

/// <summary>
/// Golden + property coverage for <see cref="MarketSegmentKey"/>, the cache/partition
/// key for the whole market-intelligence stack (MarketStatisticsCalculator stamps it on
/// every MarketStatistics row; SwotBuilder looks its MarketTrends row up by it).
///
/// The canonical string, its field order, its labels, its separators and the 12-byte
/// SHA-256 truncation are a PERSISTED contract: changing any of them silently
/// repartitions every cached segment and makes every SWOT lookup miss, with no other
/// test failing. The golden literals below are computed independently (sha256 of the
/// exact UTF-8 canonical string, first 12 bytes, lowercase hex) rather than by calling
/// the production code, so a refactor of the canonical layout fails here.
///
/// Two defects are deliberately PINNED (see the NOTE comments): duplicate locations are
/// not collapsed, and negative prices collide with zero. Fixing either must break the
/// pinning test by design — that is the signal to update this file, not silently drift.
/// </summary>
[Trait("Category", "Unit")]
public class MarketSegmentKeyTests
{
    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private static MarketQuery Query(
        decimal? minPrice = null,
        decimal? maxPrice = null,
        decimal? minLengthFt = null,
        decimal? maxLengthFt = null,
        string? make = null,
        string? model = null,
        IReadOnlyList<string>? locations = null,
        int topCount = 10)
        => new(minPrice, maxPrice, minLengthFt, maxLengthFt, make, model,
            locations ?? Array.Empty<string>(), topCount);

    /// <summary>
    /// Independent re-implementation of the digest step ONLY (sha256 → first 12 bytes →
    /// lowercase hex). The canonical string is supplied by the test, never by production
    /// code, so the canonical layout itself stays golden-pinned.
    /// </summary>
    private static string DigestOf(string canonical)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)), 0, 12)
            .ToLowerInvariant();

    // ------------------------------------------------------------------
    // Golden: the canonical string and its digest
    // ------------------------------------------------------------------

    [Fact]
    public void Compute_EmptyQuery_MatchesGoldenDigestOfAllAnyCanonicalString()
    {
        // The canonical string for a fully-unconstrained query.
        const string canonical = "p=any|l=any|mk=any|mo=any|r=any";
        // Hard-coded golden — sha256("p=any|l=any|mk=any|mo=any|r=any")[0..12] as hex.
        const string golden = "29d44360b1f4f1232005151a";

        Assert.Equal(golden, DigestOf(canonical));

        var actual = MarketSegmentKey.Compute(Query());

        Assert.Equal(golden, actual);
    }

    [Fact]
    public void Compute_FullyPopulatedQuery_MatchesGoldenDigestOfCanonicalString()
    {
        // 50000/25000 => 2, 125000/25000 => 5, 30/5 => 6, 45/5 => 9,
        // locations sorted ordinal + lowercased => "california,florida".
        const string canonical = "p=2_5|l=6_9|mk=beneteau|mo=oceanis 40|r=california,florida";
        const string golden = "6912010e5a11aad5fb5fce5f";

        Assert.Equal(golden, DigestOf(canonical));

        var actual = MarketSegmentKey.Compute(Query(
            minPrice: 50_000m,
            maxPrice: 125_000m,
            minLengthFt: 30m,
            maxLengthFt: 45m,
            make: "Beneteau",
            model: "Oceanis 40",
            locations: new[] { "Florida", "California" }));

        Assert.Equal(golden, actual);
    }

    [Fact]
    public void Compute_OnlyMinPriceSet_UsesDashForTheAbsentBound()
    {
        const string canonical = "p=1_-|l=any|mk=any|mo=any|r=any";
        Assert.Equal(DigestOf(canonical), MarketSegmentKey.Compute(Query(minPrice: 30_000m)));
    }

    [Fact]
    public void Compute_OnlyMaxLengthSet_UsesDashForTheAbsentBound()
    {
        const string canonical = "p=any|l=-_8|mk=any|mo=any|r=any";
        Assert.Equal(DigestOf(canonical), MarketSegmentKey.Compute(Query(maxLengthFt: 40m)));
    }

    // ------------------------------------------------------------------
    // Shape contract
    // ------------------------------------------------------------------

    [Fact]
    public void Compute_AlwaysReturns24LowercaseHexChars()
    {
        var queries = new[]
        {
            Query(),
            Query(minPrice: 1m),
            Query(make: "Hunter"),
            Query(locations: new[] { "Maine" }),
            Query(minPrice: 0m, maxPrice: 999_999m, minLengthFt: 0m, maxLengthFt: 200m,
                make: "X", model: "Y", locations: new[] { "a", "b", "c" })
        };

        foreach (var q in queries)
        {
            var key = MarketSegmentKey.Compute(q);
            Assert.Equal(24, key.Length);
            Assert.Matches("^[0-9a-f]{24}$", key);
        }
    }

    [Fact]
    public void Compute_DistinctSegments_ProduceDistinctKeys()
    {
        var keys = new[]
        {
            MarketSegmentKey.Compute(Query()),
            MarketSegmentKey.Compute(Query(minPrice: 30_000m)),
            MarketSegmentKey.Compute(Query(maxPrice: 30_000m)),
            MarketSegmentKey.Compute(Query(make: "hunter")),
            MarketSegmentKey.Compute(Query(model: "hunter")),
            MarketSegmentKey.Compute(Query(locations: new[] { "hunter" }))
        };

        Assert.Equal(keys.Length, keys.Distinct().Count());
    }

    // ------------------------------------------------------------------
    // Bucket boundaries — half-open at the 25000 / 5 edges
    // ------------------------------------------------------------------

    [Fact]
    public void Compute_PriceBucketEdge_IsHalfOpenAt25000()
    {
        var below = MarketSegmentKey.Compute(Query(minPrice: 24_999m));
        var atEdge = MarketSegmentKey.Compute(Query(minPrice: 25_000m));
        var topOfBucket = MarketSegmentKey.Compute(Query(minPrice: 49_999m));

        Assert.NotEqual(below, atEdge);
        Assert.Equal(atEdge, topOfBucket);
    }

    [Fact]
    public void Compute_PriceBucketTruncatesTowardZero_NotRounds()
    {
        // 24_999 / 25_000 == 0.99996 -> bucket 0, same as 1m. A Math.Round would
        // put 24_999 in bucket 1 and break this.
        Assert.Equal(
            MarketSegmentKey.Compute(Query(minPrice: 1m)),
            MarketSegmentKey.Compute(Query(minPrice: 24_999m)));
    }

    [Fact]
    public void Compute_LengthBucketEdge_IsHalfOpenAt5()
    {
        var below = MarketSegmentKey.Compute(Query(minLengthFt: 4.99m));
        var atEdge = MarketSegmentKey.Compute(Query(minLengthFt: 5m));
        var topOfBucket = MarketSegmentKey.Compute(Query(minLengthFt: 9.99m));

        Assert.NotEqual(below, atEdge);
        Assert.Equal(atEdge, topOfBucket);
    }

    [Fact]
    public void Compute_MaxBoundIsBucketedToo_NotPassedThroughRaw()
    {
        // Two different raw maxima inside the same bucket must collapse...
        Assert.Equal(
            MarketSegmentKey.Compute(Query(maxPrice: 25_000m)),
            MarketSegmentKey.Compute(Query(maxPrice: 49_999m)));
        // ...and two in different buckets must not.
        Assert.NotEqual(
            MarketSegmentKey.Compute(Query(maxPrice: 49_999m)),
            MarketSegmentKey.Compute(Query(maxPrice: 50_000m)));
    }

    [Fact]
    public void Compute_ZeroBoundIsNotTreatedAsAbsent()
    {
        // MinPrice=0 must key differently from MinPrice=null ("0_-" vs "any").
        Assert.NotEqual(
            MarketSegmentKey.Compute(Query()),
            MarketSegmentKey.Compute(Query(minPrice: 0m)));
        Assert.NotEqual(
            MarketSegmentKey.Compute(Query()),
            MarketSegmentKey.Compute(Query(minLengthFt: 0m)));
    }

    [Fact]
    public void Compute_MinAndMaxAreNotInterchangeable()
    {
        Assert.NotEqual(
            MarketSegmentKey.Compute(Query(minPrice: 50_000m)),
            MarketSegmentKey.Compute(Query(maxPrice: 50_000m)));
    }

    [Fact]
    public void Compute_PriceAndLengthBucketsDoNotShareASlot()
    {
        // Same numeric bucket value ("2_-"), different field: must differ.
        Assert.NotEqual(
            MarketSegmentKey.Compute(Query(minPrice: 50_000m)),
            MarketSegmentKey.Compute(Query(minLengthFt: 10m)));
    }

    /// <summary>
    /// NOTE — PINNED DEFECT. Negative bounds collide with zero because the bucket is an
    /// integer truncation: (int)(-1000m / 25000m) == 0 == (int)(0m / 25000m). A query for
    /// "price under -1000" therefore shares a cache partition with "price from 0". Reported,
    /// not fixed. If the production code starts flooring or rejecting negatives, this test
    /// fails by design.
    /// </summary>
    [Fact]
    public void Compute_NegativePrice_CollidesWithZero_PinnedDefect()
    {
        Assert.Equal(
            MarketSegmentKey.Compute(Query(minPrice: 0m)),
            MarketSegmentKey.Compute(Query(minPrice: -1000m)));

        // Same truncation-toward-zero collision on the length axis.
        Assert.Equal(
            MarketSegmentKey.Compute(Query(minLengthFt: 0m)),
            MarketSegmentKey.Compute(Query(minLengthFt: -4m)));
    }

    // ------------------------------------------------------------------
    // Location normalisation
    // ------------------------------------------------------------------

    [Fact]
    public void Compute_LocationOrderIsIrrelevant_AndEntriesAreTrimmedAndLowercased()
    {
        var a = MarketSegmentKey.Compute(Query(locations: new[] { "Florida", "Texas" }));
        var b = MarketSegmentKey.Compute(Query(locations: new[] { "Texas", "Florida" }));
        var c = MarketSegmentKey.Compute(Query(locations: new[] { " texas ", "FLORIDA" }));

        Assert.Equal(a, b);
        Assert.Equal(a, c);
    }

    [Fact]
    public void Compute_WhitespaceOnlyLocationEntriesAreDropped()
    {
        Assert.Equal(
            MarketSegmentKey.Compute(Query(locations: new[] { "fl" })),
            MarketSegmentKey.Compute(Query(locations: new[] { "FL", "  ", "" })));
    }

    [Fact]
    public void Compute_EmptyAndNullLocationListsBothMeanAny()
    {
        var viaEmpty = MarketSegmentKey.Compute(Query(locations: Array.Empty<string>()));
        var viaNull = MarketSegmentKey.Compute(Query(locations: null!));
        var viaAllWhitespace = MarketSegmentKey.Compute(Query(locations: new[] { " ", "\t" }));

        Assert.Equal(DigestOf("p=any|l=any|mk=any|mo=any|r=any"), viaEmpty);
        Assert.Equal(viaEmpty, viaNull);
        // All-whitespace collapses to the empty join "" — which is NOT "any".
        Assert.NotEqual(viaEmpty, viaAllWhitespace);
        Assert.Equal(DigestOf("p=any|l=any|mk=any|mo=any|r="), viaAllWhitespace);
    }

    [Fact]
    public void Compute_LocationsAreSortedOrdinal_UppercaseAlreadyFoldedAway()
    {
        // Ordinal sort on the already-lowercased values: "california" < "florida" < "texas".
        const string canonical = "p=any|l=any|mk=any|mo=any|r=california,florida,texas";
        Assert.Equal(
            DigestOf(canonical),
            MarketSegmentKey.Compute(Query(locations: new[] { "Texas", "California", "FLORIDA" })));
    }

    /// <summary>
    /// NOTE — PINNED DEFECT. NormalizeRegion trims, lowercases and sorts but never
    /// Distinct()s, so the SAME logical query keyed with a duplicated location lands in a
    /// DIFFERENT cache partition ("fl" vs "fl,fl"). Reported, not fixed. Adding .Distinct()
    /// to NormalizeRegion must fail this test by design.
    /// </summary>
    [Fact]
    public void Compute_DuplicateLocationsAreNotCollapsed_PinnedDefect()
    {
        var single = MarketSegmentKey.Compute(Query(locations: new[] { "FL" }));
        var duplicated = MarketSegmentKey.Compute(Query(locations: new[] { "FL", "fl" }));

        Assert.NotEqual(single, duplicated);
        Assert.Equal(DigestOf("p=any|l=any|mk=any|mo=any|r=fl,fl"), duplicated);
    }

    // ------------------------------------------------------------------
    // Make / Model normalisation
    // ------------------------------------------------------------------

    [Fact]
    public void Compute_MakeAndModelAreTrimmedAndLowercased()
    {
        Assert.Equal(
            MarketSegmentKey.Compute(Query(make: "beneteau")),
            MarketSegmentKey.Compute(Query(make: "  Beneteau ")));
        Assert.Equal(
            MarketSegmentKey.Compute(Query(model: "oceanis 40")),
            MarketSegmentKey.Compute(Query(model: "\tOCEANIS 40\n")));
    }

    [Fact]
    public void Compute_BlankMakeIsEquivalentToNull()
    {
        var viaNull = MarketSegmentKey.Compute(Query(make: null));
        Assert.Equal(viaNull, MarketSegmentKey.Compute(Query(make: "   ")));
        Assert.Equal(viaNull, MarketSegmentKey.Compute(Query(make: "")));
    }

    [Fact]
    public void Compute_LiteralAnyMakeCollidesWithAbsentMake_PinnedAmbiguity()
    {
        // "any" is the sentinel, so a manufacturer literally named "Any" is
        // indistinguishable from "no make filter". Documented, not fixed.
        Assert.Equal(
            MarketSegmentKey.Compute(Query(make: null)),
            MarketSegmentKey.Compute(Query(make: "Any")));
    }

    [Fact]
    public void Compute_FieldLabelsAreLoadBearing_MakeAndModelDoNotSwap()
    {
        // Kills a mutation that drops the "mk="/"mo=" labels from the canonical join:
        // without labels both queries canonicalise to "...|x|any|..." vs "...|any|x|..."
        // — still distinct — but dropping BOTH labels AND the ordering guard is the real
        // risk, so also assert against the exact canonical strings.
        var makeOnly = MarketSegmentKey.Compute(Query(make: "x"));
        var modelOnly = MarketSegmentKey.Compute(Query(model: "x"));

        Assert.NotEqual(makeOnly, modelOnly);
        Assert.Equal(DigestOf("p=any|l=any|mk=x|mo=any|r=any"), makeOnly);
        Assert.Equal(DigestOf("p=any|l=any|mk=any|mo=x|r=any"), modelOnly);
    }

    [Fact]
    public void Compute_UnicodeMakeIsLowercasedInvariantly_AndRoundTripsToItsCanonicalString()
    {
        const string canonical = "p=any|l=any|mk=bénéteau|mo=any|r=any";
        Assert.Equal(DigestOf(canonical), MarketSegmentKey.Compute(Query(make: " BÉNÉTEAU ")));
    }

    [Fact]
    public void Compute_TopCountIsNotPartOfTheSegmentKey()
    {
        // TopCount is a presentation concern (how many rows to return), not a segment
        // dimension — two page sizes must share one cached segment.
        Assert.Equal(
            MarketSegmentKey.Compute(Query(make: "hunter", topCount: 5)),
            MarketSegmentKey.Compute(Query(make: "hunter", topCount: 500)));
    }

    // ------------------------------------------------------------------
    // Properties (seeded generative loops — no FsCheck in this project)
    // ------------------------------------------------------------------

    [Fact]
    public void Compute_IsDeterministicAndOrderInsensitive_OverSeededRandomQueries()
    {
        var rng = new Random(20260822);
        var states = new[] { "florida", "Texas", " Maine ", "CA", "rhode island", "wa" };

        for (var i = 0; i < 200; i++)
        {
            var locations = Enumerable.Range(0, rng.Next(0, 4))
                .Select(_ => states[rng.Next(states.Length)])
                .ToList();

            var q = new MarketQuery(
                rng.Next(0, 2) == 0 ? null : rng.Next(0, 500_000),
                rng.Next(0, 2) == 0 ? null : rng.Next(0, 500_000),
                rng.Next(0, 2) == 0 ? null : rng.Next(0, 120),
                rng.Next(0, 2) == 0 ? null : rng.Next(0, 120),
                rng.Next(0, 2) == 0 ? null : "Make" + rng.Next(0, 5),
                rng.Next(0, 2) == 0 ? null : "Model" + rng.Next(0, 5),
                locations,
                rng.Next(1, 50));

            var first = MarketSegmentKey.Compute(q);

            // Determinism: same input, same key, every time.
            Assert.Equal(first, MarketSegmentKey.Compute(q));
            Assert.Equal(24, first.Length);

            // Commutativity over Locations: reversing the list never changes the key.
            var reversed = q with { Locations = locations.AsEnumerable().Reverse().ToList() };
            Assert.Equal(first, MarketSegmentKey.Compute(reversed));

            // TopCount is never a key dimension.
            Assert.Equal(first, MarketSegmentKey.Compute(q with { TopCount = q.TopCount + 1 }));
        }
    }

    [Fact]
    public void Compute_PriceBucketIsMonotonicNonDecreasing_OverSeededRandomPairs()
    {
        // Anything inside the same 25k window keys identically; anything in a higher
        // window keys differently. Pins the bucket WIDTH, not just the edge.
        var rng = new Random(4242);

        for (var i = 0; i < 200; i++)
        {
            var bucket = rng.Next(0, 40);
            var offsetA = rng.Next(0, 25_000);
            var offsetB = rng.Next(0, 25_000);

            var a = MarketSegmentKey.Compute(Query(minPrice: bucket * 25_000m + offsetA));
            var b = MarketSegmentKey.Compute(Query(minPrice: bucket * 25_000m + offsetB));
            var next = MarketSegmentKey.Compute(Query(minPrice: (bucket + 1) * 25_000m));

            Assert.Equal(a, b);
            Assert.NotEqual(a, next);
        }
    }
}
