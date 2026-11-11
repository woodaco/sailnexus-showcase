using SailNexus.DTOs.Boats;

namespace SailNexus.DTOs.Common;

public class OptimizationSuggestion
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public SuggestionType Type { get; set; }
    public string CurrentSchedule { get; set; } = string.Empty;
    public string SuggestedSchedule { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public int ImpactScore { get; set; } // 1-10
}