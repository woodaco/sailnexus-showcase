namespace SailNexus.DTOs.Analytics;

public class PricingOpportunityDto
{
    public int ListingId { get; set; }
    public string BoatDetails { get; set; } = string.Empty;
    public decimal CurrentPrice { get; set; }
    public decimal MarketPrice { get; set; }
    public decimal PotentialSavings { get; set; }
    public string OpportunityType { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}