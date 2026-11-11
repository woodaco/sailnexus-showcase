using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Configuration;

/// <summary>
/// Admin-editable exclusion rule applied by the crawl frontier before any
/// LLM scoring. Replaces the hardcoded keyword/regex list that previously
/// lived inside <c>url_discovery_service.py</c>.
///
/// A rule with <see cref="Domain"/> = null is global. A rule with a populated
/// <see cref="Domain"/> applies only to URLs on that host (exact match after
/// www stripping). Per-domain rules override globals.
/// </summary>
public class UrlExclusionRule
{
    public int Id { get; set; }

    /// <summary>
    /// Domain the rule applies to, or null for a global rule. Matched
    /// case-insensitively against the hostname of each discovered URL after
    /// the www. prefix is stripped.
    /// </summary>
    [MaxLength(255)]
    public string? Domain { get; set; }

    /// <summary>
    /// One of <see cref="Constants.UrlClassificationDefaults.ExclusionRuleType"/>
    /// — determines how <see cref="Pattern"/> is interpreted.
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string RuleType { get; set; } = Constants.UrlClassificationDefaults.ExclusionRuleType.Keyword;

    /// <summary>
    /// The match pattern itself. Interpretation depends on <see cref="RuleType"/>:
    ///  <list type="bullet">
    ///  <item><c>keyword</c>: case-insensitive substring match on the URL path.</item>
    ///  <item><c>path_pattern</c>: regex matched against the URL path.</item>
    ///  <item><c>regex</c>: regex matched against the full URL.</item>
    ///  </list>
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string Pattern { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable reason for the rule. Surfaced in the admin UI and the
    /// exclusion log so operators can understand why URLs were dropped.
    /// </summary>
    [MaxLength(500)]
    public string? Reason { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Evaluation order — lower numbers win. Rarely needed but allows ordering
    /// when multiple patterns could match (e.g., a permissive global rule and
    /// a more specific per-domain override).
    /// </summary>
    public int Priority { get; set; } = 100;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// The user who created the rule, if any. Null for seeded/global rules.
    /// </summary>
    public int? CreatedByUserId { get; set; }
}
