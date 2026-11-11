using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Boats;

/// <summary>
/// Request to contact a broker about a listing
/// </summary>
public class ContactBrokerRequest
{
    [Required]
    [MaxLength(100)]
    public string UserName { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    [EmailAddress]
    public string UserEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? UserPhone { get; set; }

    /// <summary>
    /// Email, Phone, Either
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string PreferredContactMethod { get; set; } = "Email";

    [Required]
    [MaxLength(2000)]
    public string Message { get; set; } = string.Empty;
}

public class ScheduleShowingRequest
{
    [Required]
    [MaxLength(100)]
    public string ContactName { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    [EmailAddress]
    public string ContactEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? ContactPhone { get; set; }

    [Required]
    public DateTime PreferredDate1 { get; set; }

    public DateTime? PreferredDate2 { get; set; }

    public DateTime? PreferredDate3 { get; set; }

    /// <summary>
    /// Morning, Afternoon, Evening, Flexible
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string PreferredTimeSlot { get; set; } = "Flexible";

    [MaxLength(1000)]
    public string? Notes { get; set; }
}

/// <summary>
/// Request for a marine survey
/// </summary>
public class SurveyRequestDto
{
    [Required]
    [MaxLength(100)]
    public string ContactName { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    [EmailAddress]
    public string ContactEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? ContactPhone { get; set; }

    /// <summary>
    /// PrePurchase, Insurance, Condition, Appraisal
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string SurveyType { get; set; } = "PrePurchase";

    [MaxLength(200)]
    public string? PreferredSurveyor { get; set; }

    [Required]
    public DateTime PreferredStartDate { get; set; }

    public DateTime? PreferredEndDate { get; set; }

    [MaxLength(1000)]
    public string? SpecialRequirements { get; set; }
}

/// <summary>
/// Financing calculator and inquiry request
/// </summary>
public class FinancingInquiryRequest
{
    [Required]
    [MaxLength(100)]
    public string ContactName { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    [EmailAddress]
    public string ContactEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? ContactPhone { get; set; }

    public decimal BoatPrice { get; set; }

    /// <summary>
    /// Down payment percentage (10-50%)
    /// </summary>
    [Range(10, 50)]
    public decimal DownPaymentPercent { get; set; } = 20m;

    /// <summary>
    /// Loan term in months: 60, 120, 180, 240
    /// </summary>
    public int LoanTermMonths { get; set; } = 120;

    /// <summary>
    /// Excellent, Good, Fair, Poor
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string CreditScoreRange { get; set; } = "Good";

    /// <summary>
    /// Whether user wants financing partner to contact them
    /// </summary>
    public bool WantsPartnerContact { get; set; }
}

public class FinancingCalculationResult
{
    public decimal BoatPrice { get; set; }
    public decimal DownPayment { get; set; }
    public decimal LoanAmount { get; set; }
    public int LoanTermMonths { get; set; }
    public decimal EstimatedAPR { get; set; }
    public decimal MonthlyPayment { get; set; }
    public decimal TotalInterest { get; set; }
    public decimal TotalCost { get; set; }
    public string CreditTier { get; set; } = string.Empty;
    public string? Notes { get; set; }
}
