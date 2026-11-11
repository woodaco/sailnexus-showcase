using SailNexus.Constants;
using Xunit;

namespace SailNexus.Tests.Unit.Constants;

/// <summary>
/// Golden lock over <see cref="DealScoreThresholds"/> — verifies that every
/// deal-score threshold constant is positive, unique, and consistent with the
/// <see cref="DealScoreThresholds.Buckets"/> collection.
/// </summary>
[Trait("Category", "Unit")]
public class DealScoreThresholdsTests
{
    /// <summary>
    /// Every deal-score minimum constant must be a positive decimal.
    /// A zero or negative threshold would accept any listing as a "deal".
    /// </summary>
    [Fact]
    public void AllMinConstants_ArePositive()
    {
        Assert.True(DealScoreThresholds.GreatDealMin > 0m, "GreatDealMin must be positive");
        Assert.True(DealScoreThresholds.GoodDealMin > 0m, "GoodDealMin must be positive");
        Assert.True(DealScoreThresholds.AnyDealMin > 0m, "AnyDealMin must be positive");
        Assert.True(DealScoreThresholds.ExcellentDealMin > 0m, "ExcellentDealMin must be positive");
        Assert.True(DealScoreThresholds.AmazingDealMin > 0m, "AmazingDealMin must be positive");
    }

    /// <summary>
    /// No two deal-score minimum constants may share the same value.
    /// Duplicate thresholds would make bucket classification ambiguous.
    /// </summary>
    [Fact]
    public void AllMinConstants_AreUnique()
    {
        var values = new[]
        {
            DealScoreThresholds.GreatDealMin,
            DealScoreThresholds.GoodDealMin,
            DealScoreThresholds.AnyDealMin,
            DealScoreThresholds.ExcellentDealMin,
            DealScoreThresholds.AmazingDealMin,
        };

        var duplicates = values
            .GroupBy(v => v)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToArray();

        Assert.Empty(duplicates);
    }

    /// <summary>
    /// Buckets must be sorted in ascending order by Value.
    /// Out-of-order buckets cause the filter dropdown to display illogical sequences.
    /// </summary>
    [Fact]
    public void Buckets_AreSortedAscending()
    {
        var buckets = DealScoreThresholds.Buckets;

        for (int i = 1; i < buckets.Count; i++)
        {
            Assert.True(
                buckets[i].Value > buckets[i - 1].Value,
                $"Bucket[{i}] value {buckets[i].Value} must be greater than Bucket[{i - 1}] value {buckets[i - 1].Value}"
            );
        }
    }

    /// <summary>
    /// Bucket labels must be non-empty. A null or empty label breaks the
    /// filter dropdown UI.
    /// </summary>
    [Fact]
    public void BucketLabels_AreNonEmpty()
    {
        foreach (var bucket in DealScoreThresholds.Buckets)
        {
            Assert.NotNull(bucket.Label);
            Assert.NotEmpty(bucket.Label);
        }
    }

    /// <summary>
    /// Bucket colors must be non-empty for all buckets that represent
    /// actual deal tiers (i.e., Value > 0). The first bucket (any score)
    /// has no deal tier, so its color may be null.
    /// </summary>
    [Fact]
    public void BucketColors_AreNonEmptyForDealTiers()
    {
        foreach (var bucket in DealScoreThresholds.Buckets)
        {
            if (bucket.Value > 0)
            {
                Assert.NotNull(bucket.Color);
                Assert.NotEmpty(bucket.Color);
            }
        }
    }

    /// <summary>
    /// Bucket badge labels must be non-empty for all deal tiers.
    /// The first bucket (any score) may have a null badge label.
    /// </summary>
    [Fact]
    public void BadgeLabels_AreNonEmptyForDealTiers()
    {
        foreach (var bucket in DealScoreThresholds.Buckets)
        {
            if (bucket.Value > 0)
            {
                Assert.NotNull(bucket.BadgeLabel);
                Assert.NotEmpty(bucket.BadgeLabel);
            }
        }
    }

    /// <summary>
    /// The start values of the deal-tier buckets must match the constant
    /// minimums exactly. A mismatch between constants and buckets means
    /// the API exposes different thresholds than the code uses for badges.
    /// </summary>
    [Fact]
    public void BucketValues_MatchConstants()
    {
        var buckets = DealScoreThresholds.Buckets;

        var anyDealBucket = buckets.FirstOrDefault(b => b.Value == DealScoreThresholds.AnyDealMin);
        Assert.NotNull(anyDealBucket);

        var goodDealBucket = buckets.FirstOrDefault(b => b.Value == DealScoreThresholds.GoodDealMin);
        Assert.NotNull(goodDealBucket);

        var greatDealBucket = buckets.FirstOrDefault(b => b.Value == DealScoreThresholds.GreatDealMin);
        Assert.NotNull(greatDealBucket);

        var excellentDealBucket = buckets.FirstOrDefault(b => b.Value == DealScoreThresholds.ExcellentDealMin);
        Assert.NotNull(excellentDealBucket);

        var amazingDealBucket = buckets.FirstOrDefault(b => b.Value == DealScoreThresholds.AmazingDealMin);
        Assert.NotNull(amazingDealBucket);
    }

    /// <summary>
    /// The first bucket must start at 0 and represent "any score".
    /// It should have null BadgeLabel and Color since it has no deal tier.
    /// </summary>
    [Fact]
    public void FirstBucket_IsAnyScoreZero()
    {
        var buckets = DealScoreThresholds.Buckets;
        Assert.NotEmpty(buckets);

        var first = buckets[0];
        Assert.Equal(0, first.Value);
        Assert.Equal("Any score", first.Label);
        Assert.Null(first.BadgeLabel);
        Assert.Null(first.Color);
    }

    /// <summary>
    /// The last bucket must start at the highest threshold (AmazingDealMin = 90).
    /// </summary>
    [Fact]
    public void LastBucket_IsHighestThreshold()
    {
        var buckets = DealScoreThresholds.Buckets;
        var last = buckets[^1];
        Assert.Equal(DealScoreThresholds.AmazingDealMin, last.Value);
    }

    /// <summary>
    /// The number of buckets must match the expected count: one for "any score"
    /// plus one for each deal tier constant.
    /// </summary>
    [Fact]
    public void BucketCount_MatchesExpected()
    {
        // 1 (any score) + 5 deal tiers (Any, Good, Great, Excellent, Amazing)
        Assert.Equal(6, DealScoreThresholds.Buckets.Count);
    }

    /// <summary>
    /// Deal tiers must be ordered by ascending minimum score in both the
    /// constants and the buckets. A mismatch causes the filter dropdown
    /// to show "Amazing" before "Good", for example.
    /// </summary>
    [Fact]
    public void ConstantsAndBuckets_OrderConsistent()
    {
        // Constants in ascending order: Any(50) < Good(60) < Great(70) < Excellent(80) < Amazing(90)
        Assert.True(
            DealScoreThresholds.AnyDealMin < DealScoreThresholds.GoodDealMin,
            "AnyDealMin must be less than GoodDealMin"
        );
        Assert.True(
            DealScoreThresholds.GoodDealMin < DealScoreThresholds.GreatDealMin,
            "GoodDealMin must be less than GreatDealMin"
        );
        Assert.True(
            DealScoreThresholds.GreatDealMin < DealScoreThresholds.ExcellentDealMin,
            "GreatDealMin must be less than ExcellentDealMin"
        );
        Assert.True(
            DealScoreThresholds.ExcellentDealMin < DealScoreThresholds.AmazingDealMin,
            "ExcellentDealMin must be less than AmazingDealMin"
        );
    }

    /// <summary>
    /// The DealScoreThreshold record must have non-null Value and Label
    /// for every bucket entry.
    /// </summary>
    [Fact]
    public void AllBucketsHaveNonNullValueAndLabel()
    {
        foreach (var bucket in DealScoreThresholds.Buckets)
        {
            Assert.True(bucket.Value >= 0, $"Bucket Value must be >= 0, got {bucket.Value}");
            Assert.NotNull(bucket.Label);
            Assert.NotEmpty(bucket.Label);
        }
    }
}
