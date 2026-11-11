namespace SailNexus.DTOs.Configuration;

/// <summary>
/// Full DTO for a URL exclusion rule. Returned by list/get endpoints and
/// mirrored to the Python scraper service.
/// </summary>
public class UrlExclusionRuleDto
{
    public int Id { get; set; }
    public string? Domain { get; set; }
    public string RuleType { get; set; } = "keyword";
    public string Pattern { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public bool IsActive { get; set; } = true;
    public int Priority { get; set; } = 100;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int? CreatedByUserId { get; set; }
}

/// <summary>
/// Create-rule request body. Everything except <see cref="Pattern"/> is
/// optional and falls through to defaults.
/// </summary>
public class CreateUrlExclusionRuleRequest
{
    public string? Domain { get; set; }
    public string? RuleType { get; set; }
    public string Pattern { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public bool? IsActive { get; set; }
    public int? Priority { get; set; }
}

/// <summary>
/// Update-rule request body. Every field is optional — only populated fields
/// are written to the row.
/// </summary>
public class UpdateUrlExclusionRuleRequest
{
    public string? Domain { get; set; }
    public string? RuleType { get; set; }
    public string? Pattern { get; set; }
    public string? Reason { get; set; }
    public bool? IsActive { get; set; }
    public int? Priority { get; set; }
}
