using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Boats;
public interface IBoatDataProcessor
{
    Task<Boat> ProcessBoatDataAsync(
        Boat? existingBoat,
        BoatDto specData,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calculate performance ratios from boat dimensions
    /// </summary>
    /// <param name="specData">Boat specification data</param>
    Task<PerformanceCalculations> CalculatePerformanceRatiosAsync(BoatDto specData);

    /// <summary>
    /// Merge specification data with existing boat data, preserving important fields
    /// </summary>
    /// <param name="existingBoat">Current boat entity</param>
    /// <param name="newSpecData">New specification data</param>
    /// <param name="overwriteExisting">Whether to overwrite existing non-null values</param>
    Task<BoatDataMergeResult> MergeBoatDataAsync(
        Boat existingBoat,
        BoatDto newSpecData,
        bool overwriteExisting = false);

    Task<List<string>> ProcessBoatImagesAsync(
        Boat boat,
        List<string> imageUrls,
        CancellationToken cancellationToken = default);

    Task UpdateDataQualityMetricsAsync(Boat boat, BoatDataValidationResult validationResult);
}

/// <summary>
/// Performance calculations computed from boat dimensions
/// </summary>
public class PerformanceCalculations
{
    public decimal? ComfortRatio { get; set; }
    public decimal? CapsizeScreeningFormula { get; set; }
    public decimal? DisplacementLengthRatio { get; set; }
    public decimal? SailAreaDisplacementRatio { get; set; }
    public decimal? BalanceDisplacementRatio { get; set; }
    public decimal? HullSpeed { get; set; }
    public decimal? PoundsPerInchImmersion { get; set; }

    public List<string> CalculationNotes { get; set; } = new();
    public Dictionary<string, string> FormulaUsed { get; set; } = new();
    public bool AllRequiredDimensionsAvailable { get; set; }
}

/// <summary>
/// Result of merging boat specification data
/// </summary>
public class BoatDataMergeResult
{
    public required Boat MergedBoat { get; set; }
    public List<string> UpdatedFields { get; set; } = new();
    public List<string> AddedFields { get; set; } = new();
    public List<string> ConflictingFields { get; set; } = new();
    public List<BoatDataMergeConflict> Conflicts { get; set; } = new();
    public bool HasSignificantChanges { get; set; }
    public decimal ChangeScore { get; set; } // 0-100, higher = more changes
}

/// <summary>
/// Conflict when merging boat data
/// </summary>
public class BoatDataMergeConflict
{
    public required string FieldName { get; set; }
    public object? ExistingValue { get; set; }
    public object? NewValue { get; set; }
    public string? Resolution { get; set; } // "KeepExisting", "UseNew", "RequiresReview"
    public string? Reason { get; set; }
    public decimal ConfidenceScore { get; set; } // Confidence in the resolution
}
