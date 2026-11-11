namespace SailNexus.DTOs.Semantic;

public class AdaptationsData
{
    /// <summary>
    /// Learning mode used for adaptations
    /// </summary>
    public string LearningMode { get; set; } = "";

    /// <summary>
    /// Context for adaptations (scraper, user, market)
    /// </summary>
    public string AdaptationContext { get; set; } = "";

    /// <summary>
    /// Overall adaptation value derived from learning
    /// </summary>
    public decimal LearningValue { get; set; }

    /// <summary>
    /// Number of new rules created during adaptation
    /// </summary>
    public int NewRulesCreated { get; set; }

    /// <summary>
    /// Number of adaptations applied to existing rules
    /// </summary>
    public int AdaptationsApplied { get; set; }

    /// <summary>
    /// Performance improvement achieved through adaptations
    /// </summary>
    public decimal PerformanceImprovement { get; set; }

    /// <summary>
    /// Number of new patterns discovered
    /// </summary>
    public int PatternsDiscovered { get; set; }

    /// <summary>
    /// Number of model updates applied
    /// </summary>
    public int ModelUpdates { get; set; }

    /// <summary>
    /// Specific scraper adaptations
    /// </summary>
    public List<ScraperAdaptation> ScraperAdaptations { get; set; } = new();

    /// <summary>
    /// User behavior learning adaptations
    /// </summary>
    public List<UserAdaptation> UserAdaptations { get; set; } = new();

    /// <summary>
    /// Market intelligence adaptations
    /// </summary>
    public List<MarketAdaptation> MarketAdaptations { get; set; } = new();

    /// <summary>
    /// Learning session data
    /// </summary>
    public SessionData SessionData { get; set; } = new();

    /// <summary>
    /// Outcome data from learning process
    /// </summary>
    public OutcomeData Outcomes { get; set; } = new();

    /// <summary>
    /// Performance metrics for the learning
    /// </summary>
    public PerformanceMetricsData PerformanceMetrics { get; set; } = new();

    /// <summary>
    /// Generated recommendations for improvement
    /// </summary>
    public List<string> Recommendations { get; set; } = new();

    /// <summary>
    /// Adaptation quality assessment
    /// </summary>
    public AdaptationQuality Quality { get; set; } = new();
}