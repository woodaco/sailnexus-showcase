using FluentAssertions;
using SailNexus.Services.Analytics;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Analytics;

/// <summary>
/// Boundary and monotonicity tests for <see cref="ConfidenceScoring"/>. These
/// helpers are a single source of truth for analytics confidence numbers so
/// every branch has an explicit test anchor.
/// </summary>
public class ConfidenceScoringTests
{
    // ---------- Composite ----------

    [Fact]
    public void Composite_ZeroSample_ReturnsZero()
    {
        var score = ConfidenceScoring.Composite(sampleSize: 0, varianceCoefficient: 0, ageHours: 0);
        score.Should().Be(0,
            "zero sample size must produce zero composite confidence regardless of variance/age, but got {0}",
            score);
    }

    [Fact]
    public void Composite_SaturationSample_ZeroVariance_FreshData_Returns100()
    {
        var sat = ConfidenceScoring.DefaultSaturationSampleSize;
        var score = ConfidenceScoring.Composite(
            sampleSize: sat,
            varianceCoefficient: 0,
            ageHours: 0);
        score.Should().Be(100,
            "saturation sample (n={0}), zero variance, age=0 should produce the maximum score, but got {1}",
            sat, score);
    }

    [Fact]
    public void Composite_AboveSaturation_SampleFactorClampsAtOne()
    {
        // Going above saturation should not exceed 100
        const int sampleSize = 10_000;
        var score = ConfidenceScoring.Composite(
            sampleSize: sampleSize,
            varianceCoefficient: 0,
            ageHours: 0);
        score.Should().Be(100,
            "sample={0} (well above saturation={1}) must clamp to 100, not exceed it; got {2}",
            sampleSize, ConfidenceScoring.DefaultSaturationSampleSize, score);
    }

    [Fact]
    public void Composite_HighVariance_VarianceFactorFlooredAt05()
    {
        // variance >= 0.5 -> variance factor = 0.5; sample sat, fresh -> expected 50
        const double variance = 0.9;
        var score = ConfidenceScoring.Composite(
            sampleSize: ConfidenceScoring.DefaultSaturationSampleSize,
            varianceCoefficient: variance,
            ageHours: 0);
        score.Should().Be(50,
            "variance={0} (>=0.5) must floor variance factor at 0.5 -> composite=50, but got {1}",
            variance, score);
    }

    [Fact]
    public void Composite_AgeAtDecayWindow_FreshnessFactor05()
    {
        // ageHours == window -> freshness factor 0.5; sample sat, zero variance -> 50
        var window = ConfidenceScoring.DefaultFreshnessDecayHours;
        var score = ConfidenceScoring.Composite(
            sampleSize: ConfidenceScoring.DefaultSaturationSampleSize,
            varianceCoefficient: 0,
            ageHours: window);
        score.Should().Be(50,
            "age==decay window ({0}h) should yield freshness factor 0.5 -> composite=50, but got {1}",
            window, score);
    }

    [Fact]
    public void Composite_AgeBeyondDecayWindow_FreshnessStaysAt05()
    {
        var window = ConfidenceScoring.DefaultFreshnessDecayHours;
        var ageHours = window * 10;
        var score = ConfidenceScoring.Composite(
            sampleSize: ConfidenceScoring.DefaultSaturationSampleSize,
            varianceCoefficient: 0,
            ageHours: ageHours);
        score.Should().Be(50,
            "age={0}h (>>window={1}h) must clamp freshness factor at 0.5 -> composite=50, but got {2}",
            ageHours, window, score);
    }

    [Fact]
    public void Composite_NegativeAge_TreatedAsZero()
    {
        const double ageHours = -100;
        var score = ConfidenceScoring.Composite(
            sampleSize: ConfidenceScoring.DefaultSaturationSampleSize,
            varianceCoefficient: 0,
            ageHours: ageHours);
        score.Should().Be(100,
            "negative age ({0}h) must be treated as 0 -> composite=100, but got {1}",
            ageHours, score);
    }

    // ---------- FromSampleSize ----------

    [Fact]
    public void FromSampleSize_Zero_ReturnsZero()
    {
        var v = ConfidenceScoring.FromSampleSize(0);
        v.Should().Be(0, "n=0 must yield zero confidence, but got {0}", v);
    }

    [Fact]
    public void FromSampleSize_Negative_ReturnsZero()
    {
        const int n = -5;
        var v = ConfidenceScoring.FromSampleSize(n);
        v.Should().Be(0, "negative n={0} must yield zero confidence, but got {1}", n, v);
    }

    [Fact]
    public void FromSampleSize_Saturation_Returns100()
    {
        var sat = ConfidenceScoring.DefaultSaturationSampleSize;
        var v = ConfidenceScoring.FromSampleSize(sat);
        v.Should().Be(100, "saturation sample size n={0} must yield 100, but got {1}", sat, v);
    }

    [Fact]
    public void FromSampleSize_IsMonotonicNonDecreasing()
    {
        int prev = -1;
        for (int n = 0; n <= 200; n += 5)
        {
            var v = ConfidenceScoring.FromSampleSize(n);
            v.Should().BeGreaterThanOrEqualTo(prev,
                "FromSampleSize must be monotonic non-decreasing: at n={0} got {1}, previous was {2}",
                n, v, prev);
            prev = v;
        }
    }

    [Fact]
    public void FromSampleSize_SqrtCurve_25PctOfSaturation_Gives50()
    {
        // sqrt(25/100) = 0.5 -> 50
        const int n = 25;
        var v = ConfidenceScoring.FromSampleSize(n);
        v.Should().Be(50,
            "sqrt-curve at n={0} (25% of saturation={1}) should give sqrt(0.25)*100=50, but got {2}",
            n, ConfidenceScoring.DefaultSaturationSampleSize, v);
    }

    // ---------- ForInventoryHealth ----------

    [Fact]
    public void ForInventoryHealth_ZeroListings_ReturnsZero()
    {
        var v = ConfidenceScoring.ForInventoryHealth(0, 0.10);
        v.Should().Be(0, "zero listings must produce zero inventory-health confidence, but got {0}", v);
    }

    [Fact]
    public void ForInventoryHealth_HighCount_10PctNew_NearMax()
    {
        // 500 listings -> sizeFactor = 1.0; newPct == baseline -> deviation factor 1.0
        const int count = 500;
        const double newPct = 0.10;
        var v = ConfidenceScoring.ForInventoryHealth(count, newPct);
        v.Should().Be(100,
            "count={0} (sizeFactor=1) with newPct={1} (== baseline) must yield 100, but got {2}",
            count, newPct, v);
    }

    [Fact]
    public void ForInventoryHealth_HighCount_50PctNew_DeviationPenaltyApplied()
    {
        // deviation |0.5-0.1|/0.1 = 4 * 0.3 = 1.2 -> factor max(0.3, -0.2) = 0.3
        const int count = 500;
        const double newPct = 0.50;
        var score = ConfidenceScoring.ForInventoryHealth(count, newPct);
        score.Should().Be(30,
            "count={0}, newPct={1} -> deviation 4x baseline must floor deviation factor at 0.3 -> 30, but got {2}",
            count, newPct, score);
    }

    [Fact]
    public void ForInventoryHealth_LowCount_ScalesLinearly()
    {
        // 100 / 500 = 0.2 sizeFactor; deviation factor 1.0 -> 20
        const int count = 100;
        const double newPct = 0.10;
        var v = ConfidenceScoring.ForInventoryHealth(count, newPct);
        v.Should().Be(20,
            "count={0}/500 = 0.2 sizeFactor with baseline newPct={1} should scale to 20, but got {2}",
            count, newPct, v);
    }

    // ---------- FromConcentration ----------

    [Fact]
    public void FromConcentration_ZeroHerfindahl_Returns100()
    {
        var v = ConfidenceScoring.FromConcentration(0);
        v.Should().Be(100, "Herfindahl=0 (perfectly diverse) must yield 100, but got {0}", v);
    }

    [Fact]
    public void FromConcentration_FullHerfindahl_ReturnsFloor()
    {
        var v = ConfidenceScoring.FromConcentration(1.0);
        v.Should().Be(30, "Herfindahl=1.0 (max concentration) must hit default floor of 30, but got {0}", v);
    }

    [Fact]
    public void FromConcentration_CustomFloor_IsRespected()
    {
        const int floor = 15;
        var v = ConfidenceScoring.FromConcentration(1.0, floor: floor);
        v.Should().Be(floor, "Herfindahl=1.0 with custom floor={0} must return that floor, but got {1}", floor, v);
    }

    [Fact]
    public void FromConcentration_MonotonicallyDecreasing()
    {
        int prev = int.MaxValue;
        for (double h = 0.0; h <= 1.0; h += 0.05)
        {
            var v = ConfidenceScoring.FromConcentration(h);
            v.Should().BeLessThanOrEqualTo(prev,
                "FromConcentration must be monotonic non-increasing: at h={0} got {1}, previous was {2}",
                h, v, prev);
            prev = v;
        }
    }

    // ---------- CoefficientOfVariation ----------

    [Fact]
    public void CoefficientOfVariation_FewerThanTwoValues_ReturnsZero()
    {
        var empty = ConfidenceScoring.CoefficientOfVariation(Array.Empty<double>());
        empty.Should().Be(0, "empty input must yield CoV=0, but got {0}", empty);
        var single = ConfidenceScoring.CoefficientOfVariation(new[] { 42.0 });
        single.Should().Be(0, "single-value input [42.0] must yield CoV=0, but got {0}", single);
    }

    [Fact]
    public void CoefficientOfVariation_ZeroMean_ReturnsZero()
    {
        var values = new[] { -1.0, 1.0 };
        var v = ConfidenceScoring.CoefficientOfVariation(values);
        v.Should().Be(0, "zero-mean input [{0}] must yield CoV=0 (avoid div-by-zero), but got {1}",
            string.Join(",", values), v);
    }

    [Fact]
    public void CoefficientOfVariation_ConstantList_ReturnsZero()
    {
        var values = new[] { 5.0, 5.0, 5.0 };
        var v = ConfidenceScoring.CoefficientOfVariation(values);
        v.Should().Be(0, "constant list [{0}] has zero variance and must yield CoV=0, but got {1}",
            string.Join(",", values), v);
    }

    [Fact]
    public void CoefficientOfVariation_ThreePoints_MatchesHandCalculation()
    {
        // values: 2, 4, 6 -> mean = 4, variance (population) = ((2-4)^2 + (4-4)^2 + (6-4)^2)/3 = 8/3
        // coeff = variance/mean^2 = (8/3)/16 = 0.1666...
        var values = new[] { 2.0, 4.0, 6.0 };
        var expected = 8.0 / 3.0 / 16.0;
        var v = ConfidenceScoring.CoefficientOfVariation(values);
        v.Should().BeApproximately(expected, 1e-9,
            "CoV([{0}]) hand-calc = (8/3)/16 = {1}, but got {2}",
            string.Join(",", values), expected, v);
    }
}
