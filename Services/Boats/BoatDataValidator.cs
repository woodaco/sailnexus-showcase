using SailNexus.DTOs.Boats;

namespace SailNexus.Services.Boats;

/// <summary>
/// Simple boat data validator - basic implementation to get enrichment working
/// </summary>
public class BoatDataValidator : IBoatDataValidator
{
    private const string IssueTypeMissing = "Missing";
    private const string IssueTypeInvalid = "Invalid";

    // Database max-length caps for normalized string fields. Keep in sync with
    // BoatListing entity configuration.
    private const int MaxLenHullTypeDetailed = 100;
    private const int MaxLenRiggingTypeDetailed = 100;
    private const int MaxLenDesignerFull = 200;
    private const int MaxLenBuilder = 200;

    private const int DefaultConsistencyScore = 85;

    public BoatDataValidator(ILogger<BoatDataValidator> logger)
    {
        // Logger reserved for future diagnostic instrumentation; currently unused.
        _ = logger;
    }

    public Task<BoatDataValidationResult> ValidateBoatDataAsync(
        BoatDto data,
        CancellationToken cancellationToken = default)
    {
        var result = new BoatDataValidationResult
        {
            IsValid = true,
            QualityScore = CalculateQualityScore(data),
            ErrorCount = 0,
            WarningCount = 0,
            RequiresManualReview = false
        };

        // Basic validation - just check if we have core data
        if (string.IsNullOrEmpty(data.Make))
        {
            result.Issues.Add(new BoatDataValidationIssue
            {
                FieldName = nameof(data.Make),
                IssueType = IssueTypeMissing,
                Description = "Make is required",
                Severity = BoatDataValidationSeverity.Error
            });
            result.ErrorCount++;
            result.IsValid = false;
        }

        if (string.IsNullOrEmpty(data.Model))
        {
            result.Issues.Add(new BoatDataValidationIssue
            {
                FieldName = nameof(data.Model),
                IssueType = IssueTypeMissing,
                Description = "Model is required",
                Severity = BoatDataValidationSeverity.Error
            });
            result.ErrorCount++;
            result.IsValid = false;
        }

        if (data.LengthOverall.HasValue && data.LengthOverall <= 0)
        {
            result.Issues.Add(new BoatDataValidationIssue
            {
                FieldName = nameof(data.LengthOverall),
                IssueType = IssueTypeInvalid,
                Description = "Length Overall must be positive",
                Severity = BoatDataValidationSeverity.Error,
                CurrentValue = data.LengthOverall
            });
            result.ErrorCount++;
            result.IsValid = false;
        }

        if (data.Displacement.HasValue && data.Displacement <= 0)
        {
            result.Issues.Add(new BoatDataValidationIssue
            {
                FieldName = nameof(data.Displacement),
                IssueType = IssueTypeInvalid,
                Description = "Displacement must be positive",
                Severity = BoatDataValidationSeverity.Error,
                CurrentValue = data.Displacement
            });
            result.ErrorCount++;
            result.IsValid = false;
        }

        return Task.FromResult(result);
    }

    public Task<PerformanceValidationResult> ValidatePerformanceCalculationsAsync(BoatDto data)
    {
        // Simple performance validation - just return what we have
        return Task.FromResult(new PerformanceValidationResult
        {
            IsValid = true,
            ValidatedComfortRatio = data.ComfortRatio,
            ValidatedCapsizeScreening = data.CapsizeScreeningFormula,
            ValidatedDisplacementLengthRatio = data.DisplacementLengthRatio,
            ValidatedSailAreaDisplacementRatio = data.SailAreaDisplacementRatio,
            ValidatedHullSpeed = data.HullSpeed
        });
    }

    public Task<ConsistencyValidationResult> ValidateDataConsistencyAsync(
        BoatDto data,
        List<BoatDto>? similarBoats = null)
    {
        // Simple consistency validation
        return Task.FromResult(new ConsistencyValidationResult
        {
            IsConsistent = true,
            ConsistencyScore = DefaultConsistencyScore
        });
    }

    public Task<BoatDto> NormalizeBoatDataAsync(BoatDto data)
    {
        // Basic normalization
        data.Make = data.Make?.Trim() ?? string.Empty;
        data.Model = data.Model?.Trim() ?? string.Empty;

        // Truncate string fields to their database max lengths to prevent truncation errors.
        data.HullTypeDetailed = TruncateAndTrim(data.HullTypeDetailed, MaxLenHullTypeDetailed);
        data.RiggingTypeDetailed = TruncateAndTrim(data.RiggingTypeDetailed, MaxLenRiggingTypeDetailed);
        data.DesignerFull = TruncateAndTrim(data.DesignerFull, MaxLenDesignerFull);
        data.Builder = TruncateAndTrim(data.Builder, MaxLenBuilder);

        return Task.FromResult(data);
    }

    /// <summary>
    /// Trims whitespace and truncates string to max length if necessary.
    /// This prevents database truncation errors.
    /// </summary>
    private static string? TruncateAndTrim(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        value = value.Trim();
        if (value.Length <= maxLength)
            return value;

        // Truncate and add ellipsis to indicate truncation
        return value[..(maxLength - 3)] + "...";
    }

    private static decimal CalculateQualityScore(BoatDto data)
    {
        var totalFields = 0;
        var filledFields = 0;

        // Core fields (higher weight)
        var coreFields = new[]
        {
            (data.Make, 10),
            (data.Model, 10),
            (data.LengthOverall?.ToString(), 8),
            (data.Beam?.ToString(), 6),
            (data.Displacement?.ToString(), 6)
        };

        foreach (var (value, weight) in coreFields)
        {
            totalFields += weight;
            if (!string.IsNullOrEmpty(value))
            {
                filledFields += weight;
            }
        }

        // Additional fields (lower weight)
        var additionalFields = new[]
        {
            (data.HullTypeDetailed, 3),
            (data.RiggingTypeDetailed, 3),
            (data.DesignerFull, 2),
            (data.Builder, 2),
            (data.YearIntroduced?.ToString(), 2)
        };

        foreach (var (value, weight) in additionalFields)
        {
            totalFields += weight;
            if (!string.IsNullOrEmpty(value))
            {
                filledFields += weight;
            }
        }

        return totalFields > 0 ? (decimal)filledFields / totalFields * 100 : 0;
    }
}
