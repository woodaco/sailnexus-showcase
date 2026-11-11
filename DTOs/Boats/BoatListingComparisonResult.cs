namespace SailNexus.DTOs.Boats;

/// <summary>
/// Result DTO for boat listing comparisons
/// </summary>
public class BoatListingComparisonResult
{
    public List<BoatListingDto> Listings { get; set; } = new();
    public Dictionary<string, ComparisonMetric> Metrics { get; set; } = new();
}

/// <summary>
/// Comparison metric for boat listing comparison results
/// </summary>
public class ComparisonMetric
{
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public Dictionary<int, object?> Values { get; set; } = new(); // ListingId/BoatId -> Value
    public int? BestListingId { get; set; }
    public int? WorstListingId { get; set; }
    public int? BestBoatId { get; set; }
    public int? WorstBoatId { get; set; }
    public object? AverageValue { get; set; }
}