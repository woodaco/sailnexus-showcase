namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for market analysis, deal detection, and comparable boat matching.
/// All market-related thresholds should be defined here, not hardcoded.
/// </summary>
public class MarketAnalysisConfiguration
{
    public int Id { get; set; }

    #region Deal Detection

    /// <summary>
    /// Percentage drop required to flag as significant price drop.
    /// Default: 5%.
    /// </summary>
    public decimal SignificantPriceDropPercent { get; set; } = 5m;

    /// <summary>
    /// Score threshold for hot deal classification (0-100).
    /// Default: 85.
    /// </summary>
    public decimal HotDealThreshold { get; set; } = 85m;

    /// <summary>
    /// Days on market scoring factor (score reduction per day).
    /// Default: 3 (100 - daysOnMarket/3).
    /// </summary>
    public decimal DaysOnMarketScoringDivisor { get; set; } = 3m;

    #endregion

    #region Comparable Matching

    /// <summary>
    /// Minimum similarity threshold for comparable boats (0-100).
    /// Default: 60.
    /// </summary>
    public decimal MinimumSimilarityThreshold { get; set; } = 60m;

    /// <summary>
    /// High similarity threshold for closely matched boats (0-100).
    /// Default: 85.
    /// </summary>
    public decimal HighSimilarityThreshold { get; set; } = 85m;

    /// <summary>
    /// Maximum number of comparables to return per listing.
    /// Default: 10.
    /// </summary>
    public int MaxComparablesPerListing { get; set; } = 10;

    /// <summary>
    /// Minimum similarity for semantic search results (0-1).
    /// Default: 0.3.
    /// </summary>
    public decimal SemanticSearchMinSimilarity { get; set; } = 0.3m;

    #endregion

    #region Financing Defaults

    /// <summary>
    /// Default down payment percentage for financing calculations.
    /// Default: 0.20 (20%).
    /// </summary>
    public decimal DefaultDownPaymentPercent { get; set; } = 0.20m;

    /// <summary>
    /// Default interest rate for financing calculations.
    /// Default: 0.065 (6.5%).
    /// </summary>
    public decimal DefaultInterestRate { get; set; } = 0.065m;

    /// <summary>
    /// Default loan term in years for financing calculations.
    /// Default: 15 years.
    /// </summary>
    public int DefaultLoanTermYears { get; set; } = 15;

    #endregion

    #region Collaborative Filtering

    /// <summary>
    /// Minimum interactions per user for collaborative filtering.
    /// Default: 3 interactions.
    /// </summary>
    public int MinInteractionsPerUser { get; set; } = 3;

    /// <summary>
    /// Minimum interactions per boat for collaborative filtering.
    /// Default: 2 interactions.
    /// </summary>
    public int MinInteractionsPerBoat { get; set; } = 2;

    /// <summary>
    /// Minimum similarity threshold for collaborative filtering (0-1).
    /// Default: 0.1.
    /// </summary>
    public decimal CollaborativeMinSimilarity { get; set; } = 0.1m;

    /// <summary>
    /// Maximum similarities to store per entity.
    /// Default: 50.
    /// </summary>
    public int MaxSimilaritiesPerEntity { get; set; } = 50;

    /// <summary>
    /// Days before similarity data expires.
    /// Default: 7 days.
    /// </summary>
    public int SimilarityExpirationDays { get; set; } = 7;

    #endregion

    #region User Submission Trust

    /// <summary>
    /// Number of approvals required for trusted user status.
    /// Default: 3 approvals.
    /// </summary>
    public int ApprovalsForTrustedUser { get; set; } = 3;

    /// <summary>
    /// Threshold for high quality submissions (0-1).
    /// Default: 0.7.
    /// </summary>
    public decimal HighQualitySubmissionThreshold { get; set; } = 0.7m;

    #endregion

    #region Extraction Learning

    /// <summary>
    /// Minimum patterns required to create an extraction rule.
    /// Default: 3 patterns.
    /// </summary>
    public int MinPatternsForExtractionRule { get; set; } = 3;

    /// <summary>
    /// Minimum confidence for extraction rule (0-1).
    /// Default: 0.6.
    /// </summary>
    public decimal MinExtractionRuleConfidence { get; set; } = 0.6m;

    #endregion

    #region Audit Fields

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}
