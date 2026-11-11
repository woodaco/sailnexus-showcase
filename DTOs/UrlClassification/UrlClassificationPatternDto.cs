namespace SailNexus.DTOs.UrlClassification;

/// <summary>
/// Wire shape for <see cref="SailNexus.Models.SemanticIntelligence.UrlClassificationPattern"/>.
///
/// Used by:
///  - The admin UI (list / override endpoint).
///  - The Python scraper's in-process pattern cache bulk-fetch at
///  <c>GET /api/python-scraper/url-patterns/bulk</c>.
///  - The Python scraper's delta refresh at
///  <c>GET /api/python-scraper/url-patterns/delta?since=...</c>.
/// </summary>
public class UrlClassificationPatternDto
{
    public int Id { get; set; }
    public string Domain { get; set; } = string.Empty;
    public string Template { get; set; } = string.Empty;
    public string TemplateHash { get; set; } = string.Empty;
    public string Category { get; set; } = "unknown";
    public double ScoreEma { get; set; }
    public double Confidence { get; set; }
    public int SupportCount { get; set; }
    public int PositiveOutcomes { get; set; }
    public int NegativeOutcomes { get; set; }
    public bool IsBlacklisted { get; set; }
    public bool IsUserOverride { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? LastObservedAt { get; set; }
    public DateTime? StaleAfter { get; set; }
}
