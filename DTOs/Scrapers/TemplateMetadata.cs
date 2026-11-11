namespace SailNexus.DTOs.Scrapers;

public class TemplateMetadata
{
    // Basic metadata
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public string GeneratedBy { get; set; } = "LLM-AutoGen";
    public string Version { get; set; } = "1.0";
    public decimal ConfidenceScore { get; set; }
    public string ModelUsed { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
    public Dictionary<string, object> AnalysisData { get; set; } = new();
    public List<string> LearningNotes { get; set; } = new();
    public int TestSuccessRate { get; set; } = 0;
    public DateTime LastTestedAt { get; set; }
    public bool IsProductionReady { get; set; } = false;

    // Advanced scraping configuration
    public bool RequiresJavaScript { get; set; } = false;
    public int RecommendedDelay { get; set; } = 2000;
    public int ExpectedItemsPerPage { get; set; } = 20;
    public string UserAgent { get; set; } = string.Empty;
    public string AcceptLanguage { get; set; } = "en-US,en;q=0.9";
    public string TargetRegion { get; set; } = string.Empty;
    public List<string> SupportedLanguages { get; set; } = new();
    public bool LanguageDetection { get; set; } = false;
    public bool MultiCurrencySupport { get; set; } = false;
    public string PrimaryCurrency { get; set; } = "USD";
    public Dictionary<string, object> AdvancedOptions { get; set; } = new();

    // AI Evolution metadata
    public int EvolutionGeneration { get; set; } = 1;
    public decimal GeneticFitnessScore { get; set; } = 0.5m;
    public List<string> ParentTemplateIds { get; set; } = new();
    public DateTime LastEvolution { get; set; } = DateTime.UtcNow;
    public int SelfHealingEvents { get; set; } = 0;
    public DateTime LastSelfHealing { get; set; }

    // Performance metadata
    public decimal PredictedLifespanDays { get; set; } = 90m;
    public decimal DegradationRate { get; set; } = 0.02m;
    public List<string> RiskFactors { get; set; } = new();
    public List<string> MaintenanceRecommendations { get; set; } = new();

    // Market intelligence
    public Dictionary<string, object> MarketInsights { get; set; } = new();
    public List<string> SeasonalPatterns { get; set; } = new();
    public Dictionary<string, decimal> PriceHistoryAnalysis { get; set; } = new();
    public List<string> ArbitrageOpportunities { get; set; } = new();
}