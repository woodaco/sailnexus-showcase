#nullable enable
namespace SailNexus.DTOs.Enrichment;

/// <summary>
/// Typed specifications from sailboatdata.com. All measurements in US units
/// (feet, pounds, square feet) since that is what the source publishes.
/// </summary>
public sealed record SailboatDataSpecs(
    decimal? LengthOverallFt,
    decimal? LengthWaterlineFt,
    decimal? BeamFt,
    decimal? DraftFt,
    decimal? DisplacementLbs,
    decimal? BallastLbs,
    decimal? SailAreaSqFt,
    string? HullType,
    string? RigType,
    string? Designer,
    string? Builder,
    int? FirstYearBuilt,
    int? LastYearBuilt);
