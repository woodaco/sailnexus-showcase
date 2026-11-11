namespace SailNexus.DTOs.Boats;

/// <summary>
/// Result of a broker inquiry submission
/// </summary>
public record BrokerInquiryResult(bool Success, string Message, int? InquiryId);

/// <summary>
/// Result of a showing request submission
/// </summary>
public record ShowingRequestResult(bool Success, string Message, int? RequestId);

/// <summary>
/// Result of a survey request submission
/// </summary>
public record SurveyRequestResult(bool Success, string Message, int? RequestId);

/// <summary>
/// Result of a financing inquiry submission
/// </summary>
public record FinancingInquiryResult(bool Success, string Message, int? InquiryId);

/// <summary>
/// Request for financing calculation (without contact details for quick calculations)
/// </summary>
public class FinancingCalculationRequest
{
    /// <summary>
    /// Boat price to use (if 0 or not provided, uses listing price)
    /// </summary>
    public decimal BoatPrice { get; set; }

    /// <summary>
    /// Down payment percentage (10-50%)
    /// </summary>
    public decimal DownPaymentPercent { get; set; } = 20m;

    /// <summary>
    /// Loan term in months: 60, 120, 180, 240
    /// </summary>
    public int LoanTermMonths { get; set; } = 120;

    /// <summary>
    /// Credit score range: Excellent, Good, Fair, Poor
    /// </summary>
    public string CreditScoreRange { get; set; } = "Good";
}
