using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Analytics;

/// <summary>
/// Per-search telemetry row for AI/hybrid search. Written asynchronously by
/// <c>SemanticSearchMetricsService</c> on every call to <c>BoatListingsManager.HybridSearchAsync</c>,
/// and later enriched with <see cref="ClickedBoatId"/> when the user clicks a result.
///
/// Drives the admin search-metrics dashboard (zero-result rate, average latency, top queries)
/// and feeds the feedback-loop sync job that sends click signals to Python's CF engine.
///
/// Write-path is best-effort: if logging fails the search itself still succeeds.
/// </summary>
public class SemanticSearchEvent
{
    public long Id { get; set; }

    /// <summary>
    /// Surrogate user ID (the integer hash LLMEngine uses). Nullable for anonymous
    /// flows that may be added later; currently AI search is Pro-only so this is always set.
    /// </summary>
    public int? UserId { get; set; }

    [Required]
    [MaxLength(500)]
    public required string Query { get; set; }

    /// <summary>
    /// Serialized <c>ExtractedSearchFilters</c> JSON, or null when the LLM extraction failed
    /// / was skipped for an empty query. Stored so we can reconstruct exactly what the LLM
    /// interpreted from a given query without re-running it.
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ExtractedFiltersJson { get; set; }

    /// <summary>LLM confidence 0-100.</summary>
    public int Confidence { get; set; }

    public int SqlResultCount { get; set; }
    public int SemanticResultCount { get; set; }
    public int TotalResultCount { get; set; }

    [Column(TypeName = "decimal(4,3)")]
    public decimal SemanticWeight { get; set; }

    public long SearchTimeMs { get; set; }

    /// <summary>
    /// True when <c>TotalResultCount == 0</c>. Stored as a computed column so the
    /// zero-result-rate dashboard query can hit an index instead of full-scanning.
    /// </summary>
    public bool ZeroResults { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(64)]
    public string? SessionId { get; set; }

    /// <summary>
    /// Populated later via <c>POST /api/listings/semantic-search-events/{id}/click</c>
    /// when the user clicks a boat from this search's result set. Used by the
    /// feedback-loop sync job to feed Python's collaborative filtering engine.
    /// </summary>
    public int? ClickedBoatId { get; set; }

    public DateTime? ClickedAt { get; set; }
}
