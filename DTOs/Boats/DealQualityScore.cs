namespace SailNexus.DTOs.Boats;

public class DealQualityScore
{
    public decimal OverallScore { get; set; } // 0-100
    public decimal PriceScore { get; set; }
    public decimal ConditionScore { get; set; }
    public decimal MarketScore { get; set; }
    public decimal LocationScore { get; set; }
    public decimal TimingScore { get; set; }
    public List<string> Strengths { get; set; } = new();
    public List<string> Weaknesses { get; set; } = new();
    public List<string> Opportunities { get; set; } = new();
    public List<string> Threats { get; set; } = new();
    public string Summary { get; set; } = "";
    public string Recommendation { get; set; } = "";
    public List<ActionItem> ActionItems { get; set; } = new();
}