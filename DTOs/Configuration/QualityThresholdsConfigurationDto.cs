namespace SailNexus.DTOs.Configuration;

public class QualityThresholdsConfigurationDto
{
    public int Id { get; set; }

    // Quality Thresholds
    public float SailboatQualityThreshold { get; set; } = 25.0f;
    public float GeneralQualityThreshold { get; set; } = 35.0f;
    public float BoatListingThreshold { get; set; } = 25.0f;
    public float YachtListingThreshold { get; set; } = 25.0f;

    // Confidence Thresholds
    public float MinConfidenceScore { get; set; } = 0.5f;
    public float ConfidenceValidityThreshold { get; set; } = 0.2f;

    // Success Rate Thresholds
    public float SuccessRateThreshold { get; set; } = 0.8f;
    public float FieldSuccessRateThreshold { get; set; } = 0.6f;

    // Extraction Review Thresholds
    public float ExtractionAutoApprovalThreshold { get; set; } = 0.9f;
    public float ExtractionReviewThreshold { get; set; } = 0.7f;
    public float ExtractionRejectionThreshold { get; set; } = 0.3f;

    // Year Validation
    public int MinimumYear { get; set; } = 1950;
    public int MaximumYear { get; set; } = 2030;

    // Price Validation
    public decimal MinPrice { get; set; } = 0m;
    public decimal MaxPrice { get; set; } = 100000000m;

    // Length Validation
    public decimal MinLength { get; set; } = 10m;
    public decimal MaxLength { get; set; } = 200m;

    // Required Fields
    public string RequiredFields { get; set; } = "[\"title\", \"price\"]";

    // Audit Fields
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Request DTO for updating quality thresholds configuration.
/// </summary>
public class UpdateQualityThresholdsConfigurationRequest
{
    // Quality Thresholds
    public float? SailboatQualityThreshold { get; set; }
    public float? GeneralQualityThreshold { get; set; }
    public float? BoatListingThreshold { get; set; }
    public float? YachtListingThreshold { get; set; }

    // Confidence Thresholds
    public float? MinConfidenceScore { get; set; }
    public float? ConfidenceValidityThreshold { get; set; }

    // Success Rate Thresholds
    public float? SuccessRateThreshold { get; set; }
    public float? FieldSuccessRateThreshold { get; set; }

    // Extraction Review Thresholds
    public float? ExtractionAutoApprovalThreshold { get; set; }
    public float? ExtractionReviewThreshold { get; set; }
    public float? ExtractionRejectionThreshold { get; set; }

    // Year Validation
    public int? MinimumYear { get; set; }
    public int? MaximumYear { get; set; }

    // Price Validation
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }

    // Length Validation
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }

    // Required Fields
    public string? RequiredFields { get; set; }
}
