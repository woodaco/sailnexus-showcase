using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Infrastructure;
using SailNexus.Models.Enums;

namespace SailNexus.Engines.Concrete;

public class FinancingEngine : IFinancingEngine
{
    // Standard marine financing APR tiers based on credit scores
    private static readonly Dictionary<CreditTier, decimal> CreditTierAPRs = new()
    {
        { CreditTier.Excellent, 6.50m },  // 750+ credit score
        { CreditTier.Good, 7.50m },       // 700-749 credit score
        { CreditTier.Fair, 10.00m },      // 650-699 credit score
        { CreditTier.Poor, 13.00m }       // Below 650 credit score
    };

    private const decimal DefaultAPR = 8.00m;
    private const decimal MinDownPaymentPercent = 10m;
    private const decimal MaxDownPaymentPercent = 50m;
    private const int MinTermMonths = 12;
    private const int MaxTermMonths = 240;
    private const decimal MinBoatPrice = 1000m;
    private const decimal PercentDivisor = 100m;
    private const int MonthsPerYear = 12;
    private const int CurrencyDecimalPlaces = 2;
    private const int LongTermLoanThresholdMonths = 180;
    private const decimal LowDownPaymentThresholdPercent = 20m;
    private const decimal SubstantialDownPaymentThresholdPercent = 30m;

    /// <inheritdoc />
    public FinancingCalculationResult CalculateFinancing(decimal boatPrice, decimal downPaymentPercent, int termMonths, string creditTier)
    {
        // Validate and clamp parameters to safe ranges
        boatPrice = Math.Max(boatPrice, 0);
        downPaymentPercent = Math.Clamp(downPaymentPercent, MinDownPaymentPercent, MaxDownPaymentPercent);
        termMonths = Math.Clamp(termMonths, MinTermMonths, MaxTermMonths);

        // Calculate core values
        var downPayment = boatPrice * (downPaymentPercent / PercentDivisor);
        var loanAmount = boatPrice - downPayment;
        var apr = GetAPRForCreditTier(creditTier);

        // Calculate monthly payment using amortization formula
        var monthlyPayment = CalculateMonthlyPayment(loanAmount, apr, termMonths);

        // Calculate totals
        var totalPayments = monthlyPayment * termMonths;
        var totalInterest = totalPayments - loanAmount;
        var totalCost = boatPrice + totalInterest;

        // Generate appropriate notes
        var notes = GenerateNotes(creditTier, downPaymentPercent, termMonths);

        return new FinancingCalculationResult
        {
            BoatPrice = Math.Round(boatPrice, CurrencyDecimalPlaces),
            DownPayment = Math.Round(downPayment, CurrencyDecimalPlaces),
            LoanAmount = Math.Round(loanAmount, CurrencyDecimalPlaces),
            LoanTermMonths = termMonths,
            EstimatedAPR = apr,
            MonthlyPayment = Math.Round(monthlyPayment, CurrencyDecimalPlaces),
            TotalInterest = Math.Round(totalInterest, CurrencyDecimalPlaces),
            TotalCost = Math.Round(totalCost, CurrencyDecimalPlaces),
            CreditTier = NormalizeCreditTier(creditTier),
            Notes = notes
        };
    }

    /// <inheritdoc />
    public decimal GetAPRForCreditTier(string creditTier)
    {
        if (string.IsNullOrWhiteSpace(creditTier))
        {
            return DefaultAPR;
        }

        if (EnumExtensions.TryParseInsensitive<CreditTier>(creditTier.Trim(), out var tier))
        {
            return CreditTierAPRs.TryGetValue(tier, out var apr) ? apr : DefaultAPR;
        }

        return DefaultAPR;
    }

    /// <inheritdoc />
    public decimal CalculateMonthlyPayment(decimal principal, decimal annualRate, int termMonths)
    {
        if (principal <= 0 || termMonths <= 0)
        {
            return 0m;
        }

        // Convert annual rate percentage to monthly decimal rate
        var monthlyRate = annualRate / PercentDivisor / MonthsPerYear;

        if (monthlyRate <= 0)
        {
            // Zero interest - simple division
            return principal / termMonths;
        }

        // Standard amortization formula: M = P * [r(1+r)^n] / [(1+r)^n - 1]
        // Where: M = monthly payment, P = principal, r = monthly rate, n = number of payments
        var rateMultiplier = (decimal)Math.Pow((double)(1 + monthlyRate), termMonths);
        var monthlyPayment = principal * (monthlyRate * rateMultiplier) / (rateMultiplier - 1);

        return monthlyPayment;
    }

    /// <inheritdoc />
    public bool ValidateFinancingParameters(decimal boatPrice, decimal downPaymentPercent, int termMonths)
    {
        if (boatPrice < MinBoatPrice)
        {
            return false;
        }

        if (downPaymentPercent < MinDownPaymentPercent || downPaymentPercent > MaxDownPaymentPercent)
        {
            return false;
        }

        if (termMonths < MinTermMonths || termMonths > MaxTermMonths)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Normalizes credit tier string to standard format
    /// </summary>
    private static string NormalizeCreditTier(string creditTier)
    {
        if (string.IsNullOrWhiteSpace(creditTier))
        {
            return CreditTier.Good.ToString();
        }

        if (EnumExtensions.TryParseInsensitive<CreditTier>(creditTier.Trim(), out var tier))
        {
            return tier.ToString();
        }

        return CreditTier.Good.ToString(); // Default tier
    }

    /// <summary>
    /// Generates contextual notes based on financing parameters
    /// </summary>
    private static string GenerateNotes(string creditTier, decimal downPaymentPercent, int termMonths)
    {
        var notes = new List<string>
        {
            "This is an estimate. Actual rates may vary based on creditworthiness and lender requirements."
        };

        // Add tier-specific advice
        var normalizedTier = NormalizeCreditTier(creditTier);
        var parsedTier = EnumExtensions.TryParseInsensitive<CreditTier>(normalizedTier, out var tier) ? tier : CreditTier.Good;
        if (parsedTier == CreditTier.Excellent)
        {
            notes.Add("Your excellent credit may qualify you for additional rate discounts.");
        }
        else if (parsedTier == CreditTier.Poor || parsedTier == CreditTier.Fair)
        {
            notes.Add("Consider improving your credit score before applying for better rates.");
        }

        // Add term-specific advice
        if (termMonths > LongTermLoanThresholdMonths)
        {
            notes.Add("Longer loan terms reduce monthly payments but increase total interest paid.");
        }

        // Add down payment advice
        if (downPaymentPercent < LowDownPaymentThresholdPercent)
        {
            notes.Add("A larger down payment may help you secure a better interest rate.");
        }
        else if (downPaymentPercent >= SubstantialDownPaymentThresholdPercent)
        {
            notes.Add("Your substantial down payment may qualify you for preferred financing terms.");
        }

        return string.Join(" ", notes);
    }
}
