using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Scheduling;

public class ScheduleOptimizationSuggestionDto
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<OptimizationSuggestion> Suggestions { get; set; } = new();
    public LoadDistributionAnalysisDto LoadAnalysis { get; set; } = new();
}