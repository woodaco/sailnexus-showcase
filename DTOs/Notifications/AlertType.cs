namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Types of data quality alerts that can be triggered during scraping operations.
/// NOTE: This enum was previously named "AlertType" which caused naming conflicts.
/// For new code, prefer using this explicitly named enum.
/// </summary>
public enum DataQualityAlertType
{
    /// <summary>
    /// Alert triggered when overall data quality drops below threshold.
    /// </summary>
    QualityDrop = 0,

    /// <summary>
    /// Alert triggered when error rate exceeds acceptable limits.
    /// </summary>
    HighErrorRate = 1,

    /// <summary>
    /// Alert triggered when required fields are missing from scraped data.
    /// </summary>
    MissingFields = 2,

    /// <summary>
    /// Alert triggered when data patterns drift significantly from baseline.
    /// </summary>
    DataDrift = 3,

    /// <summary>
    /// Alert triggered when values fall outside expected ranges.
    /// </summary>
    AnomalousValues = 4,

    /// <summary>
    /// Alert triggered when data fails validation rules.
    /// </summary>
    FailedValidation = 5,

    /// <summary>
    /// Alert triggered when a price reduction is detected.
    /// </summary>
    PriceReduction = 6
}

