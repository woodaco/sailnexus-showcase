using SailNexus.Models.Listings;

namespace SailNexus.Services.Boats;

/// <summary>
/// Concrete impl of <see cref="IBoatSpecsScrapingValidator"/>. Pure logic — no
/// I/O dependencies beyond logging.
/// </summary>
public sealed class BoatSpecsScrapingValidator : IBoatSpecsScrapingValidator
{
    private readonly ILogger<BoatSpecsScrapingValidator> _logger;

    public BoatSpecsScrapingValidator(ILogger<BoatSpecsScrapingValidator> logger)
    {
        _logger = logger;
    }

    public Task<ScrapingValidationResult> ValidateScrapedDataAsync(BoatSpecsScrapingResult scrapedData, Boat? existingBoat = null)
    {
        _logger.LogDebug("Validating scraped data for boat specifications");

        var result = new ScrapingValidationResult
        {
            IsValid = true,
            ConfidenceScore = 1.0m,
            Errors = new List<string>(),
            Warnings = new List<string>(),
            FieldValidation = new Dictionary<string, FieldValidationDetails>()
        };

        try
        {
            if (scrapedData.Data == null)
            {
                result.IsValid = false;
                result.Errors.Add("No scraped data available");
                return Task.FromResult(result);
            }

            var data = scrapedData.Data;

            BoatSpecsValidationRules.ValidateField(result, "Make", data.Make, existingBoat?.Make, required: true);
            BoatSpecsValidationRules.ValidateField(result, "Model", data.Model, existingBoat?.Model, required: true);

            BoatSpecsValidationRules.ValidateNumericField(result, "LengthOverall", data.LengthOverall, existingBoat?.LengthOverall, min: 10, max: 500);
            BoatSpecsValidationRules.ValidateNumericField(result, "Beam", data.Beam, existingBoat?.Beam, min: 3, max: 100);
            BoatSpecsValidationRules.ValidateNumericField(result, "Draft", data.Draft, existingBoat?.Draft, min: 0.5m, max: 50);
            BoatSpecsValidationRules.ValidateNumericField(result, "Displacement", data.Displacement, existingBoat?.Displacement, min: 1000, max: 200000);

            // Cross-validate dimensions.
            if (data.Beam.HasValue && data.LengthOverall.HasValue && data.Beam > data.LengthOverall)
            {
                result.Warnings.Add("Beam is greater than length overall - this seems unusual");
                result.ConfidenceScore -= 0.2m;
            }

            var validFields = result.FieldValidation.Count(f => !f.Value.IsConflicting);
            var totalFields = result.FieldValidation.Count;

            if (totalFields > 0)
            {
                result.ConfidenceScore = Math.Max(0, result.ConfidenceScore * (validFields / (decimal)totalFields));
            }

            result.IsValid = result.Errors.Count == 0 && result.ConfidenceScore >= 0.5m;

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating scraped data");
            result.IsValid = false;
            result.Errors.Add($"Validation error: {ex.Message}");
            return Task.FromResult(result);
        }
    }
}

/// <summary>
/// Field-level validation helpers extracted from the former
/// BoatScrapingService.JobsAndValidation partial. Internal static — not
/// registered in DI; callers pass the in-progress result and the values to
/// check.
/// </summary>
internal static class BoatSpecsValidationRules
{
    public static void ValidateField(
        ScrapingValidationResult result,
        string fieldName,
        string? scrapedValue,
        string? existingValue,
        bool required = false)
    {
        var validation = new FieldValidationDetails
        {
            FieldName = fieldName,
            ScrapedValue = scrapedValue,
            ExistingValue = existingValue,
            ConfidenceScore = 1.0m
        };

        if (required && string.IsNullOrEmpty(scrapedValue))
        {
            result.Errors.Add($"{fieldName} is required but not found");
            validation.ValidationMessage = "Required field missing";
            validation.ConfidenceScore = 0;
        }
        else if (!string.IsNullOrEmpty(existingValue) && !string.IsNullOrEmpty(scrapedValue) &&
                 !string.Equals(existingValue, scrapedValue, StringComparison.OrdinalIgnoreCase))
        {
            validation.IsConflicting = true;
            validation.ValidationMessage = "Value conflicts with existing data";
            validation.ConfidenceScore = 0.5m;
            result.Warnings.Add($"{fieldName} conflicts: existing='{existingValue}', scraped='{scrapedValue}'");
        }
        else
        {
            validation.ValidationMessage = "Valid";
        }

        result.FieldValidation[fieldName] = validation;
    }

    public static void ValidateNumericField(
        ScrapingValidationResult result,
        string fieldName,
        decimal? scrapedValue,
        decimal? existingValue,
        decimal? min = null,
        decimal? max = null)
    {
        var validation = new FieldValidationDetails
        {
            FieldName = fieldName,
            ScrapedValue = scrapedValue,
            ExistingValue = existingValue,
            ConfidenceScore = 1.0m
        };

        if (scrapedValue.HasValue)
        {
            if (min.HasValue && scrapedValue < min)
            {
                result.Warnings.Add($"{fieldName} value {scrapedValue} is below expected minimum {min}");
                validation.ConfidenceScore = 0.3m;
            }
            if (max.HasValue && scrapedValue > max)
            {
                result.Warnings.Add($"{fieldName} value {scrapedValue} is above expected maximum {max}");
                validation.ConfidenceScore = 0.3m;
            }

            if (existingValue.HasValue)
            {
                var percentDiff = Math.Abs((scrapedValue.Value - existingValue.Value) / existingValue.Value) * 100;
                if (percentDiff > 20) // More than 20% difference
                {
                    validation.IsConflicting = true;
                    validation.ConfidenceScore = 0.5m;
                    result.Warnings.Add($"{fieldName} differs significantly: existing={existingValue}, scraped={scrapedValue} ({percentDiff:F1}% diff)");
                }
            }
        }

        validation.ValidationMessage = validation.ConfidenceScore >= 0.7m ? "Valid"
            : validation.ConfidenceScore >= 0.5m ? "Questionable"
            : "Invalid";

        result.FieldValidation[fieldName] = validation;
    }
}
