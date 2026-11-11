using SailNexus.Models.Analytics;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Best-effort telemetry writer for AI/hybrid search. Records one
/// <see cref="SemanticSearchEvent"/> row per call to <c>BoatListingsManager.HybridSearchAsync</c>,
/// plus click-through updates. Never blocks the search response — failures are swallowed
/// so a transient DB blip doesn't break search for the user.
///
/// Drives:
/// - Admin search-metrics dashboard (usage, latency, zero-result rate)
/// - Feedback-loop sync job (clicks → Python CF engine)
/// </summary>
public interface ISemanticSearchMetricsService
{
    /// <summary>
    /// Fire-and-forget record of a completed hybrid search. Returns the generated event ID
    /// so callers can thread it through the response for click-tracking attribution.
    /// Returns null when persistence fails.
    /// </summary>
    Task<long?> RecordSearchEventAsync(SemanticSearchEvent evt, CancellationToken ct = default);

    /// <summary>
    /// Attribute a user click to a previously-logged search event.
    /// Idempotent: multiple clicks update <c>ClickedBoatId</c>/<c>ClickedAt</c> to the latest value.
    /// </summary>
    Task<bool> RecordClickAsync(long searchEventId, int boatId, CancellationToken ct = default);

    /// <summary>
    /// Aggregate stats over the last <paramref name="days"/> days for the admin dashboard.
    /// </summary>
    Task<SemanticSearchMetricsDto> GetMetricsAsync(int days = 7, CancellationToken ct = default);
}

public sealed class SemanticSearchMetricsDto
{
    public int TotalQueries { get; set; }
    public int ZeroResultQueries { get; set; }
    public double ZeroResultRate { get; set; }
    public double AverageSearchTimeMs { get; set; }
    public int UniqueUsers { get; set; }
    public int ClickedEvents { get; set; }
    public double ClickThroughRate { get; set; }
    public List<TopQueryDto> TopQueries { get; set; } = new();
}

public sealed class TopQueryDto
{
    public string Query { get; set; } = "";
    public int Count { get; set; }
    public double AverageResultCount { get; set; }
}
