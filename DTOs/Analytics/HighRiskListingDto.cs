namespace SailNexus.DTOs.Analytics;

public class HighRiskListingDto
{
    public int ListingId { get; set; }
    public string BoatDetails { get; set; } = string.Empty;
    public decimal RiskScore { get; set; }
    public List<string> RiskReasons { get; set; } = new();
    public decimal PotentialLoss { get; set; }
}