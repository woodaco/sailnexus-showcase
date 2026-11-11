using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Extractions;
using System.Text.Json;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Shared mapping helpers for the five narrow ExtractionReview services
/// (Reader, Writer, Moderator, BulkModerator, Stats). Replaces the private
/// MapToDto helper that used to live on the old partial-class god-service.
/// </summary>
internal static class ExtractionReviewMapping
{
    public static ExtractionReviewDto MapToDto(ExtractionReview review, ILogger logger)
    {
        var dto = new ExtractionReviewDto
        {
            Id = review.Id,
            ExtractionCaptureId = review.ExtractionCaptureId,
            BoatListingId = review.BoatListingId,
            Status = review.Status,
            ReviewedAt = review.ReviewedAt,
            ReviewedByUserId = review.ReviewedByUserId,
            ReviewedByUserName = review.ReviewedByUser?.DisplayName,
            ReviewNotes = review.ReviewNotes,
            AutoApproved = review.AutoApproved,
            QualityScore = review.QualityScore,
            QualityLevel = review.QualityLevel,
            FieldsEditedCount = review.FieldsEditedCount,
            CreatedAt = review.CreatedAt,
            UpdatedAt = review.UpdatedAt
        };

        if (!string.IsNullOrEmpty(review.FieldCorrectionsJson))
        {
            try
            {
                dto.FieldCorrections = JsonSerializer.Deserialize<List<FieldCorrectionDto>>(review.FieldCorrectionsJson) ?? new();
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Failed to deserialize FieldCorrectionsJson for review {ReviewId}", review.Id);
                dto.FieldCorrections = new();
            }
        }

        if (!string.IsNullOrEmpty(review.FlaggedFieldsJson))
        {
            try
            {
                var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                dto.FlaggedFields = JsonSerializer.Deserialize<List<FlaggedFieldDto>>(review.FlaggedFieldsJson, jsonOptions) ?? new();
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Failed to deserialize FlaggedFieldsJson for review {ReviewId}", review.Id);
                dto.FlaggedFields = new();
            }
        }

        if (review.ExtractionCapture != null)
        {
            dto.ExtractionCapture = new ExtractionCaptureMinimalDto
            {
                Id = review.ExtractionCapture.Id,
                SourceUrl = review.ExtractionCapture.SourceUrl,
                Domain = review.ExtractionCapture.Domain,
                ExtractionSuccess = review.ExtractionCapture.ExtractionSuccess,
                QualityScore = review.ExtractionCapture.QualityScore,
                QualityLevel = review.ExtractionCapture.QualityLevel,
                ExtractedDataJson = review.ExtractionCapture.ExtractedDataJson,
                CapturedAt = review.ExtractionCapture.CapturedAt
            };

            // Thread frontier metadata into the review DTO so the moderator
            // sees WHY the crawler chose this URL.
            dto.FrontierScore = review.ExtractionCapture.FrontierScore;
            dto.FrontierCategory = review.ExtractionCapture.FrontierCategory;
            dto.FrontierScoreTier = review.ExtractionCapture.FrontierScoreTier;
            dto.FrontierTemplateHash = review.ExtractionCapture.FrontierTemplateHash;
        }

        return dto;
    }

    /// <summary>
    /// Whitelist of BoatListing fields the moderator can correct from a review.
    /// Reflection-set on the listing via <see cref="IExtractionReviewListingBuilder.ApplyFieldCorrectionsToListing"/>.
    /// </summary>
    public static readonly HashSet<string> AllowedCorrectionFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "Title", "Price", "Currency", "Year", "Length", "Beam", "Draft", "Displacement",
        "HullMaterial", "RigType", "EngineType", "EnginePower", "EngineHours",
        "FuelType", "FuelCapacity", "WaterCapacity", "Cabins", "Berths", "Heads",
        "Location", "Description", "Condition", "Manufacturer", "Model"
    };
}
