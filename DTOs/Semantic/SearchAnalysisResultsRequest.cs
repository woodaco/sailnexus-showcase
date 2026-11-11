using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for searching semantic analysis results
/// </summary>
public class SearchAnalysisResultsRequest
{
    public string? SearchTerm { get; set; }
    public List<SemanticAnalysisType>? AnalysisTypes { get; set; }
    public List<int>? ScraperIds { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public bool? SuccessOnly { get; set; }
    public int Skip { get; set; } = 0;
    public int Take { get; set; } = 50;
}