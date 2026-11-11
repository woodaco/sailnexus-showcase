namespace SailNexus.DTOs.Boats;

/// <summary>
/// Coverage metric for data coverage statistics
/// </summary>
public class CoverageMetric
{
    public string FieldName { get; set; } = string.Empty;
    public int TotalRecords { get; set; }
    public int PopulatedRecords { get; set; }
    public decimal CoveragePercentage { get; set; }
}