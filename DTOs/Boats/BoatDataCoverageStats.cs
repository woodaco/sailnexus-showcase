namespace SailNexus.DTOs.Boats;

public class BoatDataCoverageStats
{
    public int TotalBoats { get; set; }
    public int BoatsWithBasicSpecs { get; set; }
    public int BoatsWithPerformanceData { get; set; }
    public int BoatsWithDesignerInfo { get; set; }
    public int BoatsWithHistoricalNotes { get; set; }
    public int BoatsWithSpecs { get; set; }
    public decimal OverallCoveragePercentage { get; set; }
    public decimal CoveragePercentage { get; set; }
    public Dictionary<string, CoverageMetric> FieldCoverage { get; set; } = new();
}