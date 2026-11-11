namespace SailNexus.DTOs.Boats;

public class BoatRecommendationDto
{
    public int BoatId { get; set; }
    public string Title { get; set; } = "";
    public decimal Price { get; set; }
    public string Location { get; set; } = "";
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string ImageUrl { get; set; } = "";
    public string? MainImageUrl { get; set; }
    public int Year { get; set; }
    public decimal LengthOverall { get; set; }
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    // Scoring and Analysis
    public decimal RecommendationScore { get; set; } // 0-100
    public decimal DealScore { get; set; }
    public decimal MatchScore { get; set; } // How well it matches user preferences
    public decimal ValueScore { get; set; } // Market value analysis
    public decimal ConditionScore { get; set; }
    /// <summary>
    /// Confidence score (0-1) indicating how reliable the recommendation is based on:
    /// - Amount of user interaction data available
    /// - Similarity to user preferences
    /// - Historical accuracy of similar recommendations
    /// </summary>
    public decimal ConfidenceScore { get; set; }
    // AI Insights
    public List<string> MatchReasons { get; set; } = new();
    public List<string> Pros { get; set; } = new();
    public List<string> Cons { get; set; } = new();
    public string AIAnalysis { get; set; } = "";
    // Financial Analysis
    public decimal? TotalOwnershipCost { get; set; }
    public decimal? MonthlyPayment { get; set; }
    public decimal? InsuranceEstimate { get; set; }
    public decimal? MaintenanceEstimate { get; set; }
    // Market Position
    public string MarketPosition { get; set; } = ""; // undervalued, fair, overpriced
    public decimal? SimilarBoatsAvgPrice { get; set; }
    public int DaysOnMarket { get; set; }
    public bool HasRecentPriceChange { get; set; }
    // Urgency and Timing
    public string UrgencyLevel { get; set; } = ""; // low, medium, high, urgent
    public string TimingAdvice { get; set; } = "";
    public bool IsSeasonalOpportunity { get; set; }
}