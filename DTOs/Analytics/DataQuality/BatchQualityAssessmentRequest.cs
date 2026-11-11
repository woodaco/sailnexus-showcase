using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Analytics.DataQuality;

public class BatchQualityAssessmentRequest
{
    [Required]
    public List<int> ListingIds { get; set; } = new();

    public bool IncludeDetailedBreakdown { get; set; } = false;
    public bool IncludeIssues { get; set; } = true;
    public bool IncludeSuggestions { get; set; } = false;
}
