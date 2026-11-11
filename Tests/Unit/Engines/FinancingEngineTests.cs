using SailNexus.Engines.Concrete;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for FinancingEngine - a pure calculation engine with no external dependencies.
/// All methods are deterministic pure functions based solely on inputs.
/// </summary>
public class FinancingEngineTests
{
    private readonly FinancingEngine _sut;

    public FinancingEngineTests()
    {
        _sut = new FinancingEngine();
    }

    #region CalculateFinancing Tests

    [Fact]
    public void CalculateFinancing_ValidInputs_ReturnsCorrectCalculation()
    {
        var boatPrice = 50000m;
        var downPaymentPercent = 20m;
        var termMonths = 60;
        var creditTier = "Good";

        var result = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, creditTier);

        Assert.True(result.BoatPrice == 50000m, $"BoatPrice should round-trip the input 50000 unchanged but was {result.BoatPrice}");
        Assert.True(result.DownPayment == 10000m, $"DownPayment should be 20% of 50000 = 10000 but was {result.DownPayment}");
        Assert.True(result.LoanAmount == 40000m, $"LoanAmount should be price - down (50000 - 10000 = 40000) but was {result.LoanAmount}");
        Assert.True(result.LoanTermMonths == 60, $"LoanTermMonths should round-trip 60 unchanged but was {result.LoanTermMonths}");
        Assert.True(result.EstimatedAPR == 7.50m, $"Good credit tier APR contract is 7.50 but was {result.EstimatedAPR}");
        Assert.True(result.CreditTier == "Good", $"CreditTier should normalize to canonical 'Good' but was '{result.CreditTier}'");
        Assert.True(result.MonthlyPayment > 0, $"MonthlyPayment should be positive but was {result.MonthlyPayment}");
        Assert.True(result.TotalInterest > 0, $"TotalInterest should be positive but was {result.TotalInterest}");
        Assert.True(result.TotalCost > boatPrice, $"TotalCost ({result.TotalCost}) should exceed boat price ({boatPrice})");
    }

    [Fact]
    public void CalculateFinancing_ExcellentCredit_Uses650APR()
    {
        var result = _sut.CalculateFinancing(100000m, 20m, 120, "Excellent");

        Assert.True(result.EstimatedAPR == 6.50m, $"Excellent credit APR contract is 6.50 but was {result.EstimatedAPR}");
        Assert.True(result.CreditTier == "Excellent", $"CreditTier should remain 'Excellent' but was '{result.CreditTier}'");
    }

    [Fact]
    public void CalculateFinancing_PoorCredit_Uses1300APR()
    {
        var result = _sut.CalculateFinancing(100000m, 20m, 120, "Poor");

        Assert.True(result.EstimatedAPR == 13.00m, $"Poor credit APR contract is 13.00 but was {result.EstimatedAPR}");
        Assert.True(result.CreditTier == "Poor", $"CreditTier should remain 'Poor' but was '{result.CreditTier}'");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Invalid")]
    [InlineData("SuperGood")]
    [InlineData("AAA")]
    public void CalculateFinancing_InvalidCreditTier_UsesDefault800APR(string? creditTier)
    {
        var result = _sut.CalculateFinancing(50000m, 20m, 60, creditTier!);

        // Assert - Default APR is 8.00, normalized tier falls back to "Good"
        Assert.True(result.EstimatedAPR == 8.00m, $"Unrecognized tier '{creditTier}' should fall back to default APR 8.00 but was {result.EstimatedAPR}");
        Assert.True(result.CreditTier == "Good", $"Unrecognized tier '{creditTier}' should normalize to fallback 'Good' but was '{result.CreditTier}'");
    }

    [Fact]
    public void CalculateFinancing_ZeroBoatPrice_ReturnsZeroPayment()
    {
        var result = _sut.CalculateFinancing(0m, 20m, 60, "Good");

        Assert.True(result.BoatPrice == 0m, $"Zero-price input should yield BoatPrice=0 but was {result.BoatPrice}");
        Assert.True(result.DownPayment == 0m, $"Zero price implies zero down payment but was {result.DownPayment}");
        Assert.True(result.LoanAmount == 0m, $"Zero price implies zero loan amount but was {result.LoanAmount}");
        Assert.True(result.MonthlyPayment == 0m, $"Zero loan should produce zero monthly payment but was {result.MonthlyPayment}");
        Assert.True(result.TotalInterest == 0m, $"Zero loan should accrue zero interest but was {result.TotalInterest}");
    }

    [Fact]
    public void CalculateFinancing_NegativeBoatPrice_ClampsToZero()
    {
        var result = _sut.CalculateFinancing(-10000m, 20m, 60, "Good");

        // Assert - negative price is clamped to 0 via Math.Max(boatPrice, 0)
        Assert.True(result.BoatPrice == 0m, $"Negative price -10000 should clamp to 0 via Math.Max but was {result.BoatPrice}");
        Assert.True(result.DownPayment == 0m, $"Clamped-to-zero price should yield zero DownPayment but was {result.DownPayment}");
        Assert.True(result.LoanAmount == 0m, $"Clamped-to-zero price should yield zero LoanAmount but was {result.LoanAmount}");
        Assert.True(result.MonthlyPayment == 0m, $"Clamped-to-zero price should yield zero MonthlyPayment but was {result.MonthlyPayment}");
    }

    [Fact]
    public void CalculateFinancing_DownPaymentBelowMin_ClampsTo10Percent()
    {
        // Arrange - minimum down payment is 10%
        var boatPrice = 50000m;
        var downPaymentPercent = 5m; // Below minimum of 10%

        var result = _sut.CalculateFinancing(boatPrice, downPaymentPercent, 60, "Good");

        // Assert - should be clamped to 10%
        Assert.True(result.DownPayment == 5000m, $"5% input should clamp up to 10% floor of 50000 = 5000 but was {result.DownPayment}");
        Assert.True(result.LoanAmount == 45000m, $"After 10% clamped down payment LoanAmount should be 45000 but was {result.LoanAmount}");
    }

    [Fact]
    public void CalculateFinancing_DownPaymentAboveMax_ClampsTo50Percent()
    {
        // Arrange - maximum down payment is 50%
        var boatPrice = 50000m;
        var downPaymentPercent = 75m; // Above maximum of 50%

        var result = _sut.CalculateFinancing(boatPrice, downPaymentPercent, 60, "Good");

        // Assert - should be clamped to 50%
        Assert.True(result.DownPayment == 25000m, $"75% input should clamp down to 50% ceiling of 50000 = 25000 but was {result.DownPayment}");
        Assert.True(result.LoanAmount == 25000m, $"After 50% clamped down payment LoanAmount should be 25000 but was {result.LoanAmount}");
    }

    [Fact]
    public void CalculateFinancing_TermBelowMin_ClampsTo12Months()
    {
        // Arrange - minimum term is 12 months
        var termMonths = 6; // Below minimum

        var result = _sut.CalculateFinancing(50000m, 20m, termMonths, "Good");

        // Assert - should be clamped to 12 months
        Assert.True(result.LoanTermMonths == 12, $"Input term {termMonths} below floor should clamp up to 12 but was {result.LoanTermMonths}");
    }

    [Fact]
    public void CalculateFinancing_TermAboveMax_ClampsTo240Months()
    {
        // Arrange - maximum term is 240 months
        var termMonths = 360; // Above maximum

        var result = _sut.CalculateFinancing(50000m, 20m, termMonths, "Good");

        // Assert - should be clamped to 240 months
        Assert.True(result.LoanTermMonths == 240, $"Input term {termMonths} above ceiling should clamp down to 240 but was {result.LoanTermMonths}");
    }

    [Fact]
    public void CalculateFinancing_TotalCost_EqualsPricePlusInterest()
    {
        var boatPrice = 75000m;
        var downPaymentPercent = 20m;
        var termMonths = 84;

        var result = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, "Good");

        // Assert - TotalCost = BoatPrice + TotalInterest
        Assert.True(result.TotalCost == result.BoatPrice + result.TotalInterest,
            $"TotalCost ({result.TotalCost}) must equal BoatPrice ({result.BoatPrice}) + TotalInterest ({result.TotalInterest}) = {result.BoatPrice + result.TotalInterest}");
    }

    [Fact]
    public void CalculateFinancing_RoundsToTwoDecimalPlaces()
    {
        // Arrange - values that produce non-round results
        var boatPrice = 33333.33m;
        var downPaymentPercent = 15m;
        var termMonths = 72;

        var result = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, "Good");

        // Assert - all monetary values should be rounded to 2 decimal places
        Assert.True(result.BoatPrice == Math.Round(result.BoatPrice, 2), $"BoatPrice {result.BoatPrice} should already be rounded to 2dp (expected {Math.Round(result.BoatPrice, 2)})");
        Assert.True(result.DownPayment == Math.Round(result.DownPayment, 2), $"DownPayment {result.DownPayment} should already be rounded to 2dp (expected {Math.Round(result.DownPayment, 2)})");
        Assert.True(result.LoanAmount == Math.Round(result.LoanAmount, 2), $"LoanAmount {result.LoanAmount} should already be rounded to 2dp (expected {Math.Round(result.LoanAmount, 2)})");
        Assert.True(result.MonthlyPayment == Math.Round(result.MonthlyPayment, 2), $"MonthlyPayment {result.MonthlyPayment} should already be rounded to 2dp (expected {Math.Round(result.MonthlyPayment, 2)})");
        Assert.True(result.TotalInterest == Math.Round(result.TotalInterest, 2), $"TotalInterest {result.TotalInterest} should already be rounded to 2dp (expected {Math.Round(result.TotalInterest, 2)})");
        Assert.True(result.TotalCost == Math.Round(result.TotalCost, 2), $"TotalCost {result.TotalCost} should already be rounded to 2dp (expected {Math.Round(result.TotalCost, 2)})");
    }

    [Theory]
    [InlineData("Excellent", 6.50)]
    [InlineData("Good", 7.50)]
    [InlineData("Fair", 10.00)]
    [InlineData("Poor", 13.00)]
    public void CalculateFinancing_AllCreditTiers_ReturnsCorrectAPR(string creditTier, decimal expectedAPR)
    {
        var result = _sut.CalculateFinancing(100000m, 20m, 120, creditTier);

        Assert.True(result.EstimatedAPR == expectedAPR, $"Tier '{creditTier}' should map to APR {expectedAPR} but was {result.EstimatedAPR}");
    }

    [Theory]
    [InlineData("excellent")]
    [InlineData("EXCELLENT")]
    [InlineData("ExCeLLeNt")]
    public void CalculateFinancing_CaseInsensitiveCreditTier_ReturnsCorrectAPR(string creditTier)
    {
        var result = _sut.CalculateFinancing(50000m, 20m, 60, creditTier);

        Assert.True(result.EstimatedAPR == 6.50m, $"Case-variant tier '{creditTier}' should still resolve to Excellent APR 6.50 but was {result.EstimatedAPR}");
        Assert.True(result.CreditTier == "Excellent", $"Case-variant tier '{creditTier}' should normalize to canonical 'Excellent' but was '{result.CreditTier}'");
    }

    [Fact]
    public void CalculateFinancing_LargeBoatPrice_CalculatesCorrectly()
    {
        // Arrange - large yacht price
        var boatPrice = 1500000m;
        var downPaymentPercent = 25m;
        var termMonths = 180;

        var result = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, "Excellent");

        Assert.True(result.BoatPrice == 1500000m, $"BoatPrice should round-trip 1500000 unchanged but was {result.BoatPrice}");
        Assert.True(result.DownPayment == 375000m, $"DownPayment should be 25% of 1.5M = 375000 but was {result.DownPayment}");
        Assert.True(result.LoanAmount == 1125000m, $"LoanAmount should be 1.5M - 375K = 1125000 but was {result.LoanAmount}");
        Assert.True(result.MonthlyPayment > 8000m, $"Large yacht loan monthly payment should exceed 8000 but was {result.MonthlyPayment}");
        Assert.True(result.TotalCost > result.BoatPrice, $"Financed TotalCost ({result.TotalCost}) must exceed BoatPrice ({result.BoatPrice}) by accrued interest");
    }

    [Fact]
    public void CalculateFinancing_GeneratesNotes()
    {
        var result = _sut.CalculateFinancing(50000m, 20m, 60, "Good");

        Assert.True(result.Notes is not null, "Notes must be populated for every financing calculation but was null");
        Assert.True(result.Notes!.Length > 0, $"Notes must be non-empty but had length {result.Notes!.Length}");
        Assert.Contains("estimate", result.Notes, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CalculateFinancing_ExcellentCredit_NotesIncludeRateDiscountInfo()
    {
        var result = _sut.CalculateFinancing(50000m, 20m, 60, "Excellent");

        Assert.Contains("excellent credit", result.Notes!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("rate discounts", result.Notes!, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Fair")]
    [InlineData("Poor")]
    public void CalculateFinancing_LowCredit_NotesIncludeImprovementAdvice(string creditTier)
    {
        var result = _sut.CalculateFinancing(50000m, 20m, 60, creditTier);

        Assert.Contains("credit score", result.Notes!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CalculateFinancing_LongTerm_NotesIncludeLongTermWarning()
    {
        // Act - term > 180 months triggers the long-term warning
        var result = _sut.CalculateFinancing(50000m, 20m, 200, "Good");

        Assert.Contains("longer loan terms", result.Notes!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("total interest", result.Notes!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CalculateFinancing_SmallDownPayment_NotesIncludeLargerDownPaymentAdvice()
    {
        // Act - down payment < 20% triggers advice
        var result = _sut.CalculateFinancing(50000m, 15m, 60, "Good");

        Assert.Contains("larger down payment", result.Notes!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CalculateFinancing_LargeDownPayment_NotesIncludePreferredTermsInfo()
    {
        // Act - down payment >= 30% triggers preferred terms info
        var result = _sut.CalculateFinancing(50000m, 35m, 60, "Good");

        Assert.Contains("substantial down payment", result.Notes!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("preferred financing terms", result.Notes!, StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region GetAPRForCreditTier Tests

    [Theory]
    [InlineData("Excellent", 6.50)]
    [InlineData("Good", 7.50)]
    [InlineData("Fair", 10.00)]
    [InlineData("Poor", 13.00)]
    public void GetAPRForCreditTier_AllTiers_ReturnsCorrectRates(string creditTier, decimal expectedAPR)
    {
        var apr = _sut.GetAPRForCreditTier(creditTier);

        Assert.True(apr == expectedAPR, $"Tier '{creditTier}' should map to APR {expectedAPR} but was {apr}");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetAPRForCreditTier_NullInput_ReturnsDefault(string? creditTier)
    {
        var apr = _sut.GetAPRForCreditTier(creditTier!);

        // Assert - Default APR is 8.00
        Assert.True(apr == 8.00m, $"Null/empty/whitespace tier ('{creditTier ?? "<null>"}') should fall back to default APR 8.00 but was {apr}");
    }

    [Theory]
    [InlineData("excellent", 6.50)]
    [InlineData("GOOD", 7.50)]
    [InlineData("fAiR", 10.00)]
    [InlineData("pOoR", 13.00)]
    public void GetAPRForCreditTier_CaseInsensitive_Works(string creditTier, decimal expectedAPR)
    {
        var apr = _sut.GetAPRForCreditTier(creditTier);

        Assert.True(apr == expectedAPR, $"Case-variant tier '{creditTier}' should still map to APR {expectedAPR} but was {apr}");
    }

    [Theory]
    [InlineData("Invalid")]
    [InlineData("SuperGood")]
    [InlineData("AAA")]
    [InlineData("123")]
    public void GetAPRForCreditTier_InvalidTier_ReturnsDefaultAPR(string creditTier)
    {
        var apr = _sut.GetAPRForCreditTier(creditTier);

        // Assert - Default APR is 8.00
        Assert.True(apr == 8.00m, $"Unrecognized tier '{creditTier}' should fall back to default APR 8.00 but was {apr}");
    }

    [Fact]
    public void GetAPRForCreditTier_TierWithWhitespace_TrimsAndReturnsCorrectAPR()
    {
        var apr = _sut.GetAPRForCreditTier("  Excellent  ");

        Assert.True(apr == 6.50m, $"'  Excellent  ' should be trimmed and map to 6.50 APR but was {apr}");
    }

    #endregion

    #region CalculateMonthlyPayment Tests

    [Fact]
    public void CalculateMonthlyPayment_KnownValues_ReturnsCorrectAmount()
    {
        // Arrange - $100,000 principal, 6.5% APR, 180 months
        // Known amortization result: ~$871.11/month
        var principal = 100000m;
        var annualRate = 6.50m;
        var termMonths = 180;

        var monthlyPayment = _sut.CalculateMonthlyPayment(principal, annualRate, termMonths);

        // Assert - within $1 of the known value
        Assert.True(
            Math.Abs(monthlyPayment - 871.11m) < 1.00m,
            $"Expected monthly payment around $871.11, got {monthlyPayment:F2}");
    }

    [Fact]
    public void CalculateMonthlyPayment_ZeroPrincipal_ReturnsZero()
    {
        var monthlyPayment = _sut.CalculateMonthlyPayment(0m, 7.50m, 60);

        Assert.True(monthlyPayment == 0m, $"Zero principal should yield zero monthly payment but was {monthlyPayment}");
    }

    [Fact]
    public void CalculateMonthlyPayment_ZeroRate_ReturnsSimpleDivision()
    {
        // Arrange - zero interest means simple principal / term
        var principal = 12000m;
        var termMonths = 12;

        var monthlyPayment = _sut.CalculateMonthlyPayment(principal, 0m, termMonths);

        Assert.True(monthlyPayment == 1000m, $"Zero-rate loan should be principal/term ({principal}/{termMonths}=1000) but was {monthlyPayment}");
    }

    [Fact]
    public void CalculateMonthlyPayment_NegativePrincipal_ReturnsZero()
    {
        var monthlyPayment = _sut.CalculateMonthlyPayment(-10000m, 7.50m, 60);

        Assert.True(monthlyPayment == 0m, $"Negative principal should be guarded to 0 payment but was {monthlyPayment}");
    }

    [Fact]
    public void CalculateMonthlyPayment_ZeroTerm_ReturnsZero()
    {
        var monthlyPayment = _sut.CalculateMonthlyPayment(40000m, 7.50m, 0);

        Assert.True(monthlyPayment == 0m, $"Zero-month term should be guarded to 0 payment (avoid divide-by-zero) but was {monthlyPayment}");
    }

    [Fact]
    public void CalculateMonthlyPayment_NegativeTermMonths_ReturnsZero()
    {
        var monthlyPayment = _sut.CalculateMonthlyPayment(40000m, 7.50m, -12);

        Assert.True(monthlyPayment == 0m, $"Negative-month term should be guarded to 0 payment but was {monthlyPayment}");
    }

    [Fact]
    public void CalculateMonthlyPayment_StandardLoan_ReturnsCorrectPayment()
    {
        // Arrange - $40,000 loan at 7.5% APR for 60 months
        var principal = 40000m;
        var annualRate = 7.50m;
        var termMonths = 60;

        var monthlyPayment = _sut.CalculateMonthlyPayment(principal, annualRate, termMonths);

        // Assert - expected monthly payment ~$800.51 based on amortization formula
        Assert.True(monthlyPayment > 799m && monthlyPayment < 802m,
            $"Expected monthly payment around $800.51, got {monthlyPayment:F2}");
    }

    [Fact]
    public void CalculateMonthlyPayment_HighInterestRate_CalculatesCorrectly()
    {
        // Arrange - 15% APR (high rate scenario)
        var principal = 50000m;
        var annualRate = 15m;
        var termMonths = 60;

        var monthlyPayment = _sut.CalculateMonthlyPayment(principal, annualRate, termMonths);

        // Assert - payment should be higher than simple principal/term due to high interest
        Assert.True(monthlyPayment > principal / termMonths,
            $"At 15% APR, monthly payment {monthlyPayment:F2} must exceed simple division {principal / termMonths:F2} due to interest accrual");
        // Expected around $1189.97
        Assert.True(monthlyPayment > 1185m && monthlyPayment < 1195m,
            $"Expected payment around $1189.97, got {monthlyPayment:F2}");
    }

    [Fact]
    public void CalculateMonthlyPayment_ShortTerm_HigherMonthlyPayment()
    {
        var principal = 30000m;
        var annualRate = 7.50m;

        var shortTermPayment = _sut.CalculateMonthlyPayment(principal, annualRate, 12);
        var longTermPayment = _sut.CalculateMonthlyPayment(principal, annualRate, 120);

        // Assert - shorter term = higher monthly payment
        Assert.True(shortTermPayment > longTermPayment,
            $"Short term ({shortTermPayment:F2}) should be higher than long term ({longTermPayment:F2})");
    }

    [Fact]
    public void CalculateMonthlyPayment_LargePrincipal_CalculatesCorrectly()
    {
        // Arrange - $1 million loan at 6.5% for 180 months
        var principal = 1000000m;
        var annualRate = 6.50m;
        var termMonths = 180;

        var monthlyPayment = _sut.CalculateMonthlyPayment(principal, annualRate, termMonths);

        // Assert - should be 10x the known $100K result (~$8711.10)
        Assert.True(monthlyPayment > 8500m && monthlyPayment < 9000m,
            $"Expected payment around $8711, got {monthlyPayment:F2}");
    }

    [Theory]
    [InlineData(10000, 5.0, 12, 856)]    // Rough expected values
    [InlineData(25000, 8.0, 48, 610)]
    [InlineData(100000, 6.0, 120, 1110)]
    public void CalculateMonthlyPayment_VariousScenarios_ReturnsReasonablePayment(
        decimal principal, decimal annualRate, int termMonths, int approximatePayment)
    {
        var monthlyPayment = _sut.CalculateMonthlyPayment(principal, annualRate, termMonths);

        // Assert - within 5% of expected
        var tolerance = approximatePayment * 0.05m;
        Assert.True(
            Math.Abs(monthlyPayment - approximatePayment) <= tolerance,
            $"Expected payment around {approximatePayment}, got {monthlyPayment:F2}");
    }

    #endregion

    #region ValidateFinancingParameters Tests

    [Fact]
    public void ValidateFinancingParameters_ValidInputs_ReturnsTrue()
    {
        var isValid = _sut.ValidateFinancingParameters(50000m, 20m, 60);

        Assert.True(isValid, "Inputs (price=50000, down=20%, term=60mo) sit inside all validator ranges and must validate true");
    }

    [Fact]
    public void ValidateFinancingParameters_PriceTooLow_ReturnsFalse()
    {
        // Arrange - minimum price is $1000
        var boatPrice = 500m;

        var isValid = _sut.ValidateFinancingParameters(boatPrice, 20m, 60);

        Assert.False(isValid, $"Price {boatPrice} below 1000 floor must fail validation but validator returned true");
    }

    [Fact]
    public void ValidateFinancingParameters_PriceAtMinimum_ReturnsTrue()
    {
        // Arrange - minimum price is $1000
        var boatPrice = 1000m;

        var isValid = _sut.ValidateFinancingParameters(boatPrice, 20m, 60);

        Assert.True(isValid, $"Price exactly at $1000 floor must validate true (inclusive bound) but was {isValid}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    public void ValidateFinancingParameters_ZeroOrNegativeBoatPrice_ReturnsFalse(decimal boatPrice)
    {
        var isValid = _sut.ValidateFinancingParameters(boatPrice, 20m, 60);

        Assert.False(isValid, $"Zero/negative price {boatPrice} must fail validation but validator returned true");
    }

    [Fact]
    public void ValidateFinancingParameters_DownPaymentTooLow_ReturnsFalse()
    {
        // Arrange - minimum down payment is 10%
        var downPaymentPercent = 5m;

        var isValid = _sut.ValidateFinancingParameters(50000m, downPaymentPercent, 60);

        Assert.False(isValid, $"Down payment {downPaymentPercent}% below 10% floor must fail but validator returned true");
    }

    [Fact]
    public void ValidateFinancingParameters_DownPaymentAtMinimum_ReturnsTrue()
    {
        // Arrange - minimum down payment is 10%
        var downPaymentPercent = 10m;

        var isValid = _sut.ValidateFinancingParameters(50000m, downPaymentPercent, 60);

        Assert.True(isValid, $"Down payment exactly at 10% floor must validate true (inclusive bound) but was {isValid}");
    }

    [Fact]
    public void ValidateFinancingParameters_DownPaymentAboveMaximum_ReturnsFalse()
    {
        // Arrange - maximum down payment is 50%
        var downPaymentPercent = 60m;

        var isValid = _sut.ValidateFinancingParameters(50000m, downPaymentPercent, 60);

        Assert.False(isValid, $"Down payment {downPaymentPercent}% above 50% ceiling must fail but validator returned true");
    }

    [Fact]
    public void ValidateFinancingParameters_DownPaymentAtMaximum_ReturnsTrue()
    {
        // Arrange - maximum down payment is 50%
        var downPaymentPercent = 50m;

        var isValid = _sut.ValidateFinancingParameters(50000m, downPaymentPercent, 60);

        Assert.True(isValid, $"Down payment exactly at 50% ceiling must validate true (inclusive bound) but was {isValid}");
    }

    [Fact]
    public void ValidateFinancingParameters_TermTooShort_ReturnsFalse()
    {
        // Arrange - minimum term is 12 months
        var termMonths = 6;

        var isValid = _sut.ValidateFinancingParameters(50000m, 20m, termMonths);

        Assert.False(isValid, $"Term {termMonths} months below 12 floor must fail but validator returned true");
    }

    [Fact]
    public void ValidateFinancingParameters_TermAtMinimum_ReturnsTrue()
    {
        // Arrange - minimum term is 12 months
        var termMonths = 12;

        var isValid = _sut.ValidateFinancingParameters(50000m, 20m, termMonths);

        Assert.True(isValid, $"Term exactly at 12-month floor must validate true (inclusive bound) but was {isValid}");
    }

    [Fact]
    public void ValidateFinancingParameters_TermTooLong_ReturnsFalse()
    {
        // Arrange - maximum term is 240 months
        var termMonths = 300;

        var isValid = _sut.ValidateFinancingParameters(50000m, 20m, termMonths);

        Assert.False(isValid, $"Term {termMonths} months above 240 ceiling must fail but validator returned true");
    }

    [Fact]
    public void ValidateFinancingParameters_TermAtMaximum_ReturnsTrue()
    {
        // Arrange - maximum term is 240 months
        var termMonths = 240;

        var isValid = _sut.ValidateFinancingParameters(50000m, 20m, termMonths);

        Assert.True(isValid, $"Term exactly at 240-month ceiling must validate true (inclusive bound) but was {isValid}");
    }

    [Theory]
    [InlineData(1000, 10, 12)]       // All at minimum boundaries
    [InlineData(1000000, 50, 240)]   // All at maximum boundaries
    [InlineData(50000, 25, 60)]      // Typical case
    [InlineData(150000, 30, 120)]    // Larger boat
    public void ValidateFinancingParameters_ValidBoundaryCases_ReturnsTrue(
        decimal boatPrice, decimal downPaymentPercent, int termMonths)
    {
        var isValid = _sut.ValidateFinancingParameters(boatPrice, downPaymentPercent, termMonths);

        Assert.True(isValid, $"Boundary-valid inputs (price={boatPrice}, down={downPaymentPercent}%, term={termMonths}mo) must validate true");
    }

    [Theory]
    [InlineData(999, 20, 60)]         // Price just below minimum ($1000)
    [InlineData(50000, 9.99, 60)]     // Down payment just below minimum (10%)
    [InlineData(50000, 50.01, 60)]    // Down payment just above maximum (50%)
    [InlineData(50000, 20, 11)]       // Term just below minimum (12)
    [InlineData(50000, 20, 241)]      // Term just above maximum (240)
    public void ValidateFinancingParameters_InvalidBoundaryCases_ReturnsFalse(
        decimal boatPrice, decimal downPaymentPercent, int termMonths)
    {
        var isValid = _sut.ValidateFinancingParameters(boatPrice, downPaymentPercent, termMonths);

        Assert.False(isValid, $"Just-out-of-range inputs (price={boatPrice}, down={downPaymentPercent}%, term={termMonths}mo) must fail validation but returned true");
    }

    #endregion

    #region Integration Tests (Method Combinations)

    [Fact]
    public void CalculateFinancing_WithValidatedParameters_ProducesConsistentResults()
    {
        var boatPrice = 75000m;
        var downPaymentPercent = 25m;
        var termMonths = 84;
        var creditTier = "Good";

        // Pre-validation
        var isValid = _sut.ValidateFinancingParameters(boatPrice, downPaymentPercent, termMonths);
        Assert.True(isValid, $"Pre-check: inputs (price={boatPrice}, down={downPaymentPercent}%, term={termMonths}mo) should validate true before calculating");

        var result = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, creditTier);

        // Assert - verify internal consistency
        var expectedDownPayment = boatPrice * (downPaymentPercent / 100m);
        var expectedLoanAmount = boatPrice - expectedDownPayment;

        Assert.True(result.DownPayment == expectedDownPayment, $"DownPayment should be {expectedDownPayment} (price * pct/100) but was {result.DownPayment}");
        Assert.True(result.LoanAmount == expectedLoanAmount, $"LoanAmount should be {expectedLoanAmount} (price - down) but was {result.LoanAmount}");

        // Monthly payment * months should equal loan amount + interest
        var totalPayments = result.MonthlyPayment * termMonths;
        Assert.True(Math.Abs(totalPayments - (result.LoanAmount + result.TotalInterest)) < 1m,
            "Total payments should approximately equal loan amount plus interest");
    }

    [Fact]
    public void MonthlyPayment_MatchesCalculateFinancingResult()
    {
        var boatPrice = 60000m;
        var downPaymentPercent = 20m;
        var termMonths = 72;
        var creditTier = "Excellent";

        var financingResult = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, creditTier);
        var apr = _sut.GetAPRForCreditTier(creditTier);
        var directMonthlyPayment = _sut.CalculateMonthlyPayment(financingResult.LoanAmount, apr, termMonths);

        // Assert - both methods should produce the same monthly payment (within rounding tolerance)
        Assert.True(
            Math.Abs(financingResult.MonthlyPayment - Math.Round(directMonthlyPayment, 2)) < 0.01m,
            $"CalculateFinancing payment ({financingResult.MonthlyPayment}) should match direct calculation ({Math.Round(directMonthlyPayment, 2)})");
    }

    [Fact]
    public void HigherAPR_ResultsInHigherMonthlyPayment()
    {
        var boatPrice = 50000m;
        var downPaymentPercent = 20m;
        var termMonths = 60;

        var excellentResult = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, "Excellent");
        var poorResult = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, "Poor");

        Assert.True(poorResult.MonthlyPayment > excellentResult.MonthlyPayment,
            $"Poor credit ({poorResult.MonthlyPayment:F2}) should result in higher monthly payment than Excellent ({excellentResult.MonthlyPayment:F2})");
        Assert.True(poorResult.TotalInterest > excellentResult.TotalInterest,
            $"Poor credit ({poorResult.TotalInterest:F2}) should result in higher total interest than Excellent ({excellentResult.TotalInterest:F2})");
    }

    [Fact]
    public void LongerTerm_ResultsInLowerMonthlyButHigherTotalInterest()
    {
        var boatPrice = 80000m;
        var downPaymentPercent = 20m;
        var creditTier = "Good";

        var shortTerm = _sut.CalculateFinancing(boatPrice, downPaymentPercent, 36, creditTier);
        var longTerm = _sut.CalculateFinancing(boatPrice, downPaymentPercent, 120, creditTier);

        Assert.True(longTerm.MonthlyPayment < shortTerm.MonthlyPayment,
            $"Longer term ({longTerm.MonthlyPayment:F2}) should have lower monthly payment than shorter term ({shortTerm.MonthlyPayment:F2})");
        Assert.True(longTerm.TotalInterest > shortTerm.TotalInterest,
            $"Longer term ({longTerm.TotalInterest:F2}) should have higher total interest than shorter term ({shortTerm.TotalInterest:F2})");
    }

    [Fact]
    public void CalculateFinancing_Deterministic_SameInputsProduceSameOutputs()
    {
        var boatPrice = 85000m;
        var downPaymentPercent = 22m;
        var termMonths = 96;
        var creditTier = "Fair";

        // Act - call twice with identical inputs
        var result1 = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, creditTier);
        var result2 = _sut.CalculateFinancing(boatPrice, downPaymentPercent, termMonths, creditTier);

        // Assert - all values must be identical (pure function)
        Assert.True(result1.BoatPrice == result2.BoatPrice, $"Pure function: BoatPrice must match between calls but was {result1.BoatPrice} vs {result2.BoatPrice}");
        Assert.True(result1.DownPayment == result2.DownPayment, $"Pure function: DownPayment must match but was {result1.DownPayment} vs {result2.DownPayment}");
        Assert.True(result1.LoanAmount == result2.LoanAmount, $"Pure function: LoanAmount must match but was {result1.LoanAmount} vs {result2.LoanAmount}");
        Assert.True(result1.LoanTermMonths == result2.LoanTermMonths, $"Pure function: LoanTermMonths must match but was {result1.LoanTermMonths} vs {result2.LoanTermMonths}");
        Assert.True(result1.EstimatedAPR == result2.EstimatedAPR, $"Pure function: EstimatedAPR must match but was {result1.EstimatedAPR} vs {result2.EstimatedAPR}");
        Assert.True(result1.MonthlyPayment == result2.MonthlyPayment, $"Pure function: MonthlyPayment must match but was {result1.MonthlyPayment} vs {result2.MonthlyPayment}");
        Assert.True(result1.TotalInterest == result2.TotalInterest, $"Pure function: TotalInterest must match but was {result1.TotalInterest} vs {result2.TotalInterest}");
        Assert.True(result1.TotalCost == result2.TotalCost, $"Pure function: TotalCost must match but was {result1.TotalCost} vs {result2.TotalCost}");
        Assert.True(result1.CreditTier == result2.CreditTier, $"Pure function: CreditTier must match but was '{result1.CreditTier}' vs '{result2.CreditTier}'");
    }

    [Fact]
    public void CalculateFinancing_HigherDownPayment_LowerMonthlyPayment()
    {
        // Arrange - same boat, different down payments
        var boatPrice = 100000m;
        var termMonths = 120;
        var creditTier = "Good";

        var lowDown = _sut.CalculateFinancing(boatPrice, 10m, termMonths, creditTier);
        var highDown = _sut.CalculateFinancing(boatPrice, 50m, termMonths, creditTier);

        Assert.True(highDown.MonthlyPayment < lowDown.MonthlyPayment,
            $"50% down ({highDown.MonthlyPayment:F2}) should be less than 10% down ({lowDown.MonthlyPayment:F2})");
        Assert.True(highDown.TotalInterest < lowDown.TotalInterest,
            $"50% down interest ({highDown.TotalInterest:F2}) should be less than 10% down interest ({lowDown.TotalInterest:F2})");
    }

    #endregion
}
