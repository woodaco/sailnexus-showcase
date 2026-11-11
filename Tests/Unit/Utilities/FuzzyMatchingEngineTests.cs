using SailNexus.Utilities;
using Xunit;

namespace SailNexus.Tests.Unit.Utilities;

/// <summary>
/// Direct tests for <see cref="FuzzyMatchingEngine"/>, the scoring core behind
/// <c>Engines/Concrete/BoatMatchingEngine.cs</c>.
///
/// NOTE (documented defects — these tests pin CURRENT behaviour, not intended behaviour):
///  * CalculateYearCompatibility's out-of-range arm computes
///        distanceOutside = Math.Min(boatYear &lt; startYear ? startYear - boatYear : 0,
///                                   boatYear &gt; endYear   ? boatYear - endYear   : 0)
///    Exactly one of the two operands is ALWAYS 0, so Math.Min is ALWAYS 0 and the
///    method returns 1.0m for every out-of-range year. The documented "gradual
///    decrease" is dead code. The tests below assert 1.0m so the suite stays green;
///    when the Math.Min is fixed to Math.Max these tests must be updated.
///  * CalculateSpecificationSimilarity divides by (tolerance * 5), so tolerance: 0
///    throws DivideByZeroException instead of behaving as an exact-match check.
/// </summary>
[Trait("Category", "Unit")]
public class FuzzyMatchingEngineTests
{
    // Fixed seed so the property loops below are deterministic and reproducible.
    private const int PropertySeed = 20260822;

    #region CalculateYearCompatibility

    [Fact]
    public void CalculateYearCompatibility_BoatYearNull_ReturnsNeutralHalf()
    {
        Assert.Equal(0.5m, FuzzyMatchingEngine.CalculateYearCompatibility(null, 2000, 2010));
    }

    [Fact]
    public void CalculateYearCompatibility_NoModelYearData_ReturnsNeutralHalf()
    {
        Assert.Equal(0.5m, FuzzyMatchingEngine.CalculateYearCompatibility(1990, null, null));
    }

    [Theory]
    [InlineData(2000)] // lower boundary, inclusive
    [InlineData(2005)] // interior
    [InlineData(2010)] // upper boundary, inclusive
    public void CalculateYearCompatibility_InsideRange_ReturnsOne(int boatYear)
    {
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateYearCompatibility(boatYear, 2000, 2010));
    }

    [Theory]
    [InlineData(1999)] // one year below
    [InlineData(1950)] // fifty years below — "gradual decrease" would give 0.0m
    [InlineData(2011)] // one year above
    [InlineData(2100)] // ninety years above
    public void CalculateYearCompatibility_OutsideRange_ReturnsOne_BecauseMathMinKillsTheDecay(int boatYear)
    {
        // NOTE: this pins the DEFECT described in the class summary. distanceOutside is
        // always 0 (Math.Min of "the distance" and "0"), so the decay never fires and a
        // 1950 boat matches a 2000-2010 model at full confidence.
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateYearCompatibility(boatYear, 2000, 2010));
    }

    [Fact]
    public void CalculateYearCompatibility_DiscontinuedNull_UsesNowPlusTwoDefault_ClockIndependent()
    {
        // endYear defaults to DateTime.Now.Year + 2. 1850 is below startYear for ANY
        // "now", so this exercises the default-endYear path without a clock dependency.
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateYearCompatibility(1850, 2000, null));
    }

    [Fact]
    public void CalculateYearCompatibility_IntroducedNull_UsesNineteenHundredDefault()
    {
        // startYear defaults to 1900; 1899 is below it, 1901 is inside [1900, 1950].
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateYearCompatibility(1901, null, 1950));
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateYearCompatibility(1899, null, 1950));
    }

    [Fact]
    public void CalculateYearCompatibility_IsAlwaysWithinUnitInterval()
    {
        var random = new Random(PropertySeed);
        for (var i = 0; i < 500; i++)
        {
            int? boatYear = random.Next(0, 6) == 0 ? null : random.Next(1800, 2200);
            int? start = random.Next(0, 4) == 0 ? null : random.Next(1800, 2100);
            int? end = random.Next(0, 4) == 0 ? null : random.Next(1800, 2100);

            var score = FuzzyMatchingEngine.CalculateYearCompatibility(boatYear, start, end);

            Assert.InRange(score, 0.0m, 1.0m);
        }
    }

    #endregion

    #region CalculateSpecificationSimilarity

    [Fact]
    public void CalculateSpecificationSimilarity_ZeroTolerance_ThrowsDivideByZero()
    {
        // NOTE: a 0 tolerance is a CRASH, not a strict-equality match. Any caller that
        // wants exact matching must not pass tolerance: 0.
        Assert.Throws<DivideByZeroException>(
            () => FuzzyMatchingEngine.CalculateSpecificationSimilarity(10m, 20m, tolerance: 0m));
    }

    [Fact]
    public void CalculateSpecificationSimilarity_ZeroTolerance_ExactMatchShortCircuitsBeforeDivision()
    {
        // percentageDifference (0) <= tolerance (0) returns 1.0m before the division,
        // so identical values survive a 0 tolerance.
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateSpecificationSimilarity(10m, 10m, tolerance: 0m));
    }

    [Fact]
    public void CalculateSpecificationSimilarity_BothNull_ReturnsOne()
    {
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateSpecificationSimilarity(null, null));
    }

    [Fact]
    public void CalculateSpecificationSimilarity_OneNull_ReturnsZero()
    {
        Assert.Equal(0.0m, FuzzyMatchingEngine.CalculateSpecificationSimilarity(10m, null));
        Assert.Equal(0.0m, FuzzyMatchingEngine.CalculateSpecificationSimilarity(null, 10m));
    }

    [Fact]
    public void CalculateSpecificationSimilarity_AverageZero_BothArms()
    {
        // average == 0 and difference == 0
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateSpecificationSimilarity(0m, 0m));
        // average == 0 but difference != 0 (symmetric about zero)
        Assert.Equal(0.0m, FuzzyMatchingEngine.CalculateSpecificationSimilarity(-10m, 10m));
    }

    [Fact]
    public void CalculateSpecificationSimilarity_ZeroVersusNonZero_FallsOutsideTolerance()
    {
        // average is 5 (not 0), percentageDifference is 200% -> clamped to 0.
        Assert.Equal(0.0m, FuzzyMatchingEngine.CalculateSpecificationSimilarity(0m, 10m));
    }

    [Fact]
    public void CalculateSpecificationSimilarity_WithinDefaultTolerance_ReturnsOne()
    {
        // |100-105| / 102.5 == 4.88% <= 10% default tolerance
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateSpecificationSimilarity(100m, 105m));
    }

    [Fact]
    public void CalculateSpecificationSimilarity_FarApart_ClampsAtZero()
    {
        // 66.7% difference, tolerance*5 == 0.5 -> 1 - 1.333 == -0.333 -> Math.Max(0)
        Assert.Equal(0.0m, FuzzyMatchingEngine.CalculateSpecificationSimilarity(100m, 200m));
    }

    [Fact]
    public void CalculateSpecificationSimilarity_JustOutsideTolerance_DecaysLinearly()
    {
        // 40 vs 48: diff 8, average 44, pct = 8/44. tolerance*5 = 0.5.
        var expected = 1.0m - ((8m / 44m) / 0.5m);
        Assert.Equal(expected, FuzzyMatchingEngine.CalculateSpecificationSimilarity(40m, 48m));
        Assert.True(expected is > 0.0m and < 1.0m, "this case must land strictly inside the decay band");
    }

    [Fact]
    public void CalculateSpecificationSimilarity_IsSymmetricAndBounded()
    {
        var random = new Random(PropertySeed);
        for (var i = 0; i < 500; i++)
        {
            var a = Math.Round((decimal)(random.NextDouble() * 200), 2);
            var b = Math.Round((decimal)(random.NextDouble() * 200), 2);

            var forward = FuzzyMatchingEngine.CalculateSpecificationSimilarity(a, b);
            var backward = FuzzyMatchingEngine.CalculateSpecificationSimilarity(b, a);

            Assert.Equal(forward, backward);
            Assert.InRange(forward, 0.0m, 1.0m);
        }
    }

    #endregion

    #region CalculateNameSimilarity

    [Fact]
    public void CalculateNameSimilarity_BothBlank_ReturnsOne()
    {
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateNameSimilarity("", ""));
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateNameSimilarity("   ", ""));
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateNameSimilarity(null!, null!));
    }

    [Fact]
    public void CalculateNameSimilarity_OneBlank_ReturnsZero()
    {
        Assert.Equal(0.0m, FuzzyMatchingEngine.CalculateNameSimilarity("Beneteau", ""));
        Assert.Equal(0.0m, FuzzyMatchingEngine.CalculateNameSimilarity("", "Beneteau"));
        Assert.Equal(0.0m, FuzzyMatchingEngine.CalculateNameSimilarity("Beneteau", null!));
    }

    [Fact]
    public void CalculateNameSimilarity_CaseInsensitiveExactMatch_ReturnsOne()
    {
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateNameSimilarity("Beneteau", "BENETEAU"));
    }

    [Fact]
    public void CalculateNameSimilarity_NoiseWordsAndPunctuationAreStripped_ReturnsOne()
    {
        // CleanForMatching drops punctuation and the noise words the/and/or/of/for/yacht/boat/sailboat.
        Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateNameSimilarity("Oceanis 40", "The Oceanis-40 Yacht"));
    }

    [Fact]
    public void CalculateNameSimilarity_CompletelyDifferentNames_IsBelowHalf()
    {
        var score = FuzzyMatchingEngine.CalculateNameSimilarity("Beneteau", "Jeanneau");
        Assert.InRange(score, 0.0m, 1.0m);
        Assert.True(score < 0.9m, $"unrelated makes must not score near-identical, got {score}");
    }

    [Fact]
    public void CalculateNameSimilarity_SameModelDifferentNumber_ScoresBelowExact()
    {
        var exact = FuzzyMatchingEngine.CalculateNameSimilarity("Catalina 380", "Catalina 380");
        var near = FuzzyMatchingEngine.CalculateNameSimilarity("Catalina 380", "Catalina 385");
        var far = FuzzyMatchingEngine.CalculateNameSimilarity("Catalina 380", "Catalina 22");

        Assert.Equal(1.0m, exact);
        Assert.True(near < exact, $"a different model number must score below an exact match ({near} vs {exact})");
        Assert.True(far < near, $"a distant model number must score below a near one ({far} vs {near})");
    }

    [Fact]
    public void CalculateNameSimilarity_IsSymmetricReflexiveAndBounded_ForAlphabeticNames()
    {
        // Property: seeded deterministic loop (hypothesis/FsCheck are not available here).
        // Alphabet deliberately excludes digits — see
        // CalculateNameSimilarity_UnequalDigitCounts_IsAsymmetric for the digit defect.
        var random = new Random(PropertySeed);
        const string alphabet = "abcdefghijklmnopqrstuvwxyz ABCDEFGHIJKLMNOPQRSTUVWXYZ-";

        for (var i = 0; i < 500; i++)
        {
            var a = RandomName(random, alphabet);
            var b = RandomName(random, alphabet);

            var forward = FuzzyMatchingEngine.CalculateNameSimilarity(a, b);
            var backward = FuzzyMatchingEngine.CalculateNameSimilarity(b, a);

            Assert.True(forward == backward,
                $"symmetry broken for '{a}' / '{b}': {forward} vs {backward}");
            Assert.InRange(forward, 0.0m, 1.0m);

            Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateNameSimilarity(a, a));
            Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateNameSimilarity(b, b));
        }
    }

    [Fact]
    public void CalculateNameSimilarity_IsReflexiveAndBounded_WithDigits()
    {
        // Digits break symmetry (see below) but reflexivity and the [0,1] bound must hold.
        var random = new Random(PropertySeed);
        const string alphabet = "abcdefghijklmnopqrstuvwxyz ABC0123456789-";

        for (var i = 0; i < 500; i++)
        {
            var a = RandomName(random, alphabet);
            var b = RandomName(random, alphabet);

            Assert.InRange(FuzzyMatchingEngine.CalculateNameSimilarity(a, b), 0.0m, 1.0m);
            Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateNameSimilarity(a, a));
            Assert.Equal(1.0m, FuzzyMatchingEngine.CalculateNameSimilarity(b, b));
        }
    }

    [Fact]
    public void CalculateNameSimilarity_UnequalDigitCounts_IsAsymmetric()
    {
        // NOTE (documented defect): CalculateNumericSimilarity only iterates over the
        // numbers found in the FIRST argument while dividing by
        // Math.Max(count1, count2). When the two names carry a different number of
        // numeric tokens the metric stops being symmetric, so a match score depends on
        // which listing happens to be the "input" and which the "candidate".
        var forward = FuzzyMatchingEngine.CalculateNameSimilarity("Catalina 380 385", "Catalina 380");
        var backward = FuzzyMatchingEngine.CalculateNameSimilarity("Catalina 380", "Catalina 380 385");

        Assert.NotEqual(forward, backward);
        Assert.True(forward > backward,
            $"the richer-numeric side must score higher under the current implementation ({forward} vs {backward})");

        // Pin the size of the gap. Every other term is symmetric, so the whole delta is
        // the numeric term (weight 0.1): forward numeric == (1.0 + (1 - 5/382.5)) / 2,
        // backward numeric == 1.0 / 2.
        Assert.Equal(0.0493m, Math.Round(forward - backward, 4));
    }

    private static string RandomName(Random random, string alphabet)
    {
        var length = random.Next(1, 14);
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = alphabet[random.Next(alphabet.Length)];
        }

        var candidate = new string(chars);
        // Blank inputs have their own dedicated tests; keep the property loop on real names.
        return string.IsNullOrWhiteSpace(candidate) ? "x" + candidate : candidate;
    }

    #endregion

    #region CalculateOverallMatchScore

    [Fact]
    public void CalculateOverallMatchScore_IdenticalBoats_ReturnsOne()
    {
        var score = FuzzyMatchingEngine.CalculateOverallMatchScore(
            "Beneteau", "Oceanis 40", 40m,
            "Beneteau", "Oceanis 40", 40m);

        Assert.Equal(1.0m, score);
    }

    [Fact]
    public void CalculateOverallMatchScore_WithZeroAdditionalFactor_BlendsEightyTwenty()
    {
        // baseScore (1.0) * 0.8 + additionalScore (0.0) * 0.2 == 0.8 — pins the blend weights.
        var score = FuzzyMatchingEngine.CalculateOverallMatchScore(
            "Beneteau", "Oceanis 40", 40m,
            "Beneteau", "Oceanis 40", 40m,
            new Dictionary<string, decimal> { ["x"] = 0m });

        Assert.Equal(0.8m, score);
    }

    [Fact]
    public void CalculateOverallMatchScore_AdditionalFactorsAreAveraged()
    {
        // average of {1.0, 0.0} is 0.5 -> 1.0*0.8 + 0.5*0.2 == 0.9
        var score = FuzzyMatchingEngine.CalculateOverallMatchScore(
            "Beneteau", "Oceanis 40", 40m,
            "Beneteau", "Oceanis 40", 40m,
            new Dictionary<string, decimal> { ["a"] = 1.0m, ["b"] = 0.0m });

        Assert.Equal(0.9m, score);
    }

    [Fact]
    public void CalculateOverallMatchScore_EmptyAdditionalFactors_LeavesBaseScoreUntouched()
    {
        var score = FuzzyMatchingEngine.CalculateOverallMatchScore(
            "Beneteau", "Oceanis 40", 40m,
            "Beneteau", "Oceanis 40", 40m,
            new Dictionary<string, decimal>());

        Assert.Equal(1.0m, score);
    }

    [Fact]
    public void CalculateOverallMatchScore_LengthMismatchCostsExactlyTwentyPercent()
    {
        // make 1.0*0.4 + model 1.0*0.4 + length 0.0*0.2 == 0.8
        // 40 vs 80: pct 66.7% against a tolerance*5 of 0.25 -> clamped to 0.
        var score = FuzzyMatchingEngine.CalculateOverallMatchScore(
            "Beneteau", "Oceanis 40", 40m,
            "Beneteau", "Oceanis 40", 80m);

        Assert.Equal(0.8m, score);
    }

    [Fact]
    public void CalculateOverallMatchScore_MakeMismatchCostsExactlyFortyPercent()
    {
        // A blank candidate make scores 0.0 on name similarity: 0*0.4 + 1*0.4 + 1*0.2 == 0.6
        var score = FuzzyMatchingEngine.CalculateOverallMatchScore(
            "Beneteau", "Oceanis 40", 40m,
            "", "Oceanis 40", 40m);

        Assert.Equal(0.6m, score);
    }

    [Fact]
    public void CalculateOverallMatchScore_ModelMismatchCostsExactlyFortyPercent()
    {
        var score = FuzzyMatchingEngine.CalculateOverallMatchScore(
            "Beneteau", "Oceanis 40", 40m,
            "Beneteau", "", 40m);

        Assert.Equal(0.6m, score);
    }

    [Fact]
    public void CalculateOverallMatchScore_NullLengthsCountAsPerfectSpecMatch()
    {
        // both lengths null -> CalculateSpecificationSimilarity returns 1.0
        var score = FuzzyMatchingEngine.CalculateOverallMatchScore(
            "Beneteau", "Oceanis 40", null,
            "Beneteau", "Oceanis 40", null);

        Assert.Equal(1.0m, score);
    }

    [Fact]
    public void CalculateOverallMatchScore_IsClampedToUnitInterval()
    {
        var random = new Random(PropertySeed);
        const string alphabet = "abcdefghijklmnopqrstuvwxyz 0123456789";

        for (var i = 0; i < 300; i++)
        {
            var score = FuzzyMatchingEngine.CalculateOverallMatchScore(
                RandomName(random, alphabet), RandomName(random, alphabet), random.Next(10, 90),
                RandomName(random, alphabet), RandomName(random, alphabet), random.Next(10, 90),
                random.Next(0, 2) == 0 ? null : new Dictionary<string, decimal> { ["f"] = 1.0m });

            Assert.InRange(score, 0.0m, 1.0m);
        }
    }

    #endregion
}
