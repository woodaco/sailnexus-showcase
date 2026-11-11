using SailNexus.DTOs.Boats;

namespace SailNexus.Engines.Abstract;

/// <summary>
/// Pure calculation engine for financing computations.
/// Contains no I/O, no database access, no external dependencies.
/// All calculations are deterministic and based solely on input parameters.
/// </summary>
public interface IFinancingEngine
{
    /// <summary>
    /// Calculates complete financing details including monthly payment, interest, and total cost
    /// </summary>
    /// <param name="boatPrice">The total boat price</param>
    /// <param name="downPaymentPercent">Down payment as a percentage (e.g., 20 for 20%)</param>
    /// <param name="termMonths">Loan term in months</param>
    /// <param name="creditTier">Credit tier: Excellent, Good, Fair, Poor</param>
    /// <returns>Complete financing calculation result</returns>
    FinancingCalculationResult CalculateFinancing(decimal boatPrice, decimal downPaymentPercent, int termMonths, string creditTier);

    /// <summary>
    /// Gets the APR for a given credit tier
    /// </summary>
    /// <param name="creditTier">Credit tier: Excellent, Good, Fair, Poor</param>
    /// <returns>Annual percentage rate as a decimal (e.g., 6.50 for 6.50%)</returns>
    decimal GetAPRForCreditTier(string creditTier);

    /// <summary>
    /// Calculates monthly payment using standard amortization formula
    /// </summary>
    /// <param name="principal">Loan principal amount</param>
    /// <param name="annualRate">Annual interest rate as percentage</param>
    /// <param name="termMonths">Number of monthly payments</param>
    /// <returns>Monthly payment amount</returns>
    decimal CalculateMonthlyPayment(decimal principal, decimal annualRate, int termMonths);

    /// <summary>
    /// Validates financing parameters
    /// </summary>
    /// <param name="boatPrice">The boat price to validate</param>
    /// <param name="downPaymentPercent">Down payment percentage to validate</param>
    /// <param name="termMonths">Loan term to validate</param>
    /// <returns>True if parameters are valid, false otherwise</returns>
    bool ValidateFinancingParameters(decimal boatPrice, decimal downPaymentPercent, int termMonths);
}
