using SailNexus.Utilities;
using Xunit;

namespace SailNexus.Tests.Unit.Utilities;

[Trait("Category", "Unit")]
public class BoatDataNormalizerConditionTests
{

    [Fact]
    public void NormalizeCondition_Null_ReturnsNull()
    {
        Assert.Null(BoatDataNormalizer.NormalizeCondition(null));
    }

    [Fact]
    public void NormalizeCondition_EmptyString_ReturnsNull()
    {
        Assert.Null(BoatDataNormalizer.NormalizeCondition(""));
    }

    [Fact]
    public void NormalizeCondition_Whitespace_ReturnsNull()
    {
        Assert.Null(BoatDataNormalizer.NormalizeCondition("   "));
    }


    [Theory]
    [InlineData("used")]
    [InlineData("Used")]
    [InlineData("USED")]
    [InlineData("brokerage")]
    [InlineData("Brokerage")]
    [InlineData("pre-owned")]
    [InlineData("preowned")]
    [InlineData("pre owned")]
    [InlineData("second hand")]
    [InlineData("secondhand")]
    [InlineData("second-hand")]
    public void NormalizeCondition_ListingStatus_ReturnsNull(string input)
    {
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual is null,
            $"Listing-status term '{input}' describes sale type, not boat condition, and must normalize to null but got '{actual}'.");
    }


    [Theory]
    [InlineData("new", "New")]
    [InlineData("New", "New")]
    [InlineData("NEW", "New")]
    [InlineData("brand new", "New")]
    [InlineData("never used", "New")]
    [InlineData("unused", "New")]
    [InlineData("factory fresh", "New")]
    public void NormalizeCondition_New(string input, string expected)
    {
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            expected == actual,
            $"Input '{input}' should normalize to '{expected}' (canonical 'New' bucket) but got '{actual}'.");
    }

    [Fact]
    public void NormalizeCondition_NewWordBoundary_NotRenew()
    {
        const string input = "brand new boat";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "New",
            $"'new' as a standalone word in '{input}' must map to 'New', got '{actual}'.");
    }

    [Fact]
    public void NormalizeCondition_RenewDoesNotMatchNew()
    {
        var actual = BoatDataNormalizer.NormalizeCondition("renewed");
        Assert.True(
            actual is null,
            $"'renewed' must NOT match the 'new' keyword (word-boundary regex check); expected null, got '{actual}'.");
    }


    [Theory]
    [InlineData("excellent")]
    [InlineData("Excellent")]
    [InlineData("pristine")]
    [InlineData("perfect")]
    [InlineData("mint")]
    [InlineData("like new")]
    [InlineData("immaculate")]
    [InlineData("superb")]
    [InlineData("outstanding")]
    [InlineData("very good")]
    [InlineData("fantastic")]
    [InlineData("great")]
    [InlineData("bristol")]
    [InlineData("turnkey")]
    [InlineData("turn key")]
    [InlineData("ready to sail")]
    [InlineData("cruise ready")]
    [InlineData("show condition")]
    public void NormalizeCondition_Excellent(string input)
    {
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Excellent",
            $"Input '{input}' is an 'Excellent'-bucket keyword; expected 'Excellent' but got '{actual}'.");
    }


    [Theory]
    [InlineData("good")]
    [InlineData("Good")]
    [InlineData("solid")]
    [InlineData("well maintained")]
    [InlineData("well-maintained")]
    [InlineData("clean")]
    [InlineData("above average")]
    [InlineData("nice")]
    [InlineData("cared for")]
    [InlineData("no issues")]
    public void NormalizeCondition_Good(string input)
    {
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Good",
            $"Input '{input}' is a 'Good'-bucket keyword; expected 'Good' but got '{actual}'.");
    }


    [Theory]
    [InlineData("fair")]
    [InlineData("Fair")]
    [InlineData("okay")]
    [InlineData("ok")]
    [InlineData("decent")]
    [InlineData("average")]
    [InlineData("functional")]
    [InlineData("usable")]
    [InlineData("weathered")]
    [InlineData("tired")]
    [InlineData("showing age")]
    public void NormalizeCondition_Fair(string input)
    {
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Fair",
            $"Input '{input}' is a 'Fair'-bucket keyword; expected 'Fair' but got '{actual}'.");
    }


    [Theory]
    [InlineData("poor")]
    [InlineData("Poor")]
    [InlineData("project")]
    [InlineData("fixer")]
    [InlineData("rough")]
    [InlineData("damaged")]
    [InlineData("derelict")]
    [InlineData("restoration")]
    [InlineData("restore")]
    [InlineData("salvage")]
    [InlineData("fixer upper")]
    [InlineData("as-is")]
    [InlineData("as is")]
    [InlineData("parts boat")]
    public void NormalizeCondition_Poor(string input)
    {
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Poor",
            $"Input '{input}' is a 'Poor'-bucket keyword; expected 'Poor' but got '{actual}'.");
    }


    [Fact]
    public void NormalizeCondition_LongText_NeedsWork_ReturnsPoor()
    {
        const string input = "Needs cosmetic repairs, gelcoat has some damage, needs work on the rigging";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Poor",
            $"Long text containing 'damage' / 'needs work' must classify as 'Poor'; got '{actual}' for input: {input}");
    }

    [Fact]
    public void NormalizeCondition_LongText_BristolCondition_ReturnsExcellent()
    {
        const string input = "Bristol condition, recently refitted";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Excellent",
            $"'Bristol condition' is a top-tier marine term and must classify as 'Excellent'; got '{actual}' for input: {input}");
    }

    [Fact]
    public void NormalizeCondition_LongText_WellMaintained_ReturnsGood()
    {
        const string input = "This boat has been well maintained by a single owner";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Good",
            $"'well maintained' must classify as 'Good'; got '{actual}' for input: {input}");
    }

    [Fact]
    public void NormalizeCondition_LongText_NeedsCosmetic_ReturnsFair()
    {
        const string input = "Hull is sound but needs cosmetic work on deck";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Fair",
            $"'needs cosmetic work' (without structural damage keywords) must classify as 'Fair'; got '{actual}' for input: {input}");
    }

    [Fact]
    public void NormalizeCondition_LongText_Project_ReturnsPoor()
    {
        const string input = "Great project boat for someone handy";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Poor",
            $"'project boat' must classify as 'Poor' even when paired with positive words like 'great'; got '{actual}' for input: {input}");
    }


    [Fact]
    public void NormalizeCondition_UnmappableText_ReturnsNull()
    {
        const string input = "some random description with no condition keywords";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual is null,
            $"Text without any condition keywords must return null; got '{actual}' for input: {input}");
    }

    [Fact]
    public void NormalizeCondition_UnknownSingleWord_ReturnsNull()
    {
        var actual = BoatDataNormalizer.NormalizeCondition("custom");
        Assert.True(
            actual is null,
            $"Unknown single word 'custom' must return null (no fallback bucket); got '{actual}'.");
    }


    [Fact]
    public void NormalizeCondition_LeadingTrailingWhitespace_Trimmed()
    {
        const string input = "  excellent  ";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Excellent",
            $"Leading/trailing whitespace must be trimmed before bucket lookup; expected 'Excellent' for '{input}', got '{actual}'.");
    }


    [Theory]
    [InlineData("EXCELLENT", "Excellent")]
    [InlineData("gOoD", "Good")]
    [InlineData("FAIR", "Fair")]
    [InlineData("POOR", "Poor")]
    [InlineData("NEW", "New")]
    public void NormalizeCondition_CaseInsensitive(string input, string expected)
    {
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            expected == actual,
            $"Bucket lookup must be case-insensitive; input '{input}' expected '{expected}' but got '{actual}'.");
    }


    [Fact]
    public void NormalizeCondition_PoorTakesPriorityOverGood()
    {
        // "needs work" is Poor even if text also contains "good"
        const string input = "Was in good shape but now needs work";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Poor",
            $"Priority order: 'needs work' (Poor) must outrank 'good' (Good) when both appear; got '{actual}' for input: {input}");
    }

    [Fact]
    public void NormalizeCondition_FairTakesPriorityOverExcellent()
    {
        // "needs cosmetic" is Fair even if text also mentions "excellent"
        const string input = "Was in excellent shape but needs cosmetic repairs";
        var actual = BoatDataNormalizer.NormalizeCondition(input);
        Assert.True(
            actual == "Fair",
            $"Priority order: 'needs cosmetic' (Fair) must outrank 'excellent' (Excellent) when both appear; got '{actual}' for input: {input}");
    }
}
