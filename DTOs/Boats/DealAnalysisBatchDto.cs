using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Boats;

/// <summary>
/// Per-id access status for a deal-analysis batch request. Distinguishes
/// "your plan can't see this feature" from "no such listing" so the UI
/// can render the correct empty state instead of conflating tier-denial
/// with empty results.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DealAnalysisAccessStatus
{
    Allowed = 0,
    DeniedTier = 1,
    NotFound = 2,
}

/// <summary>
/// Request body for POST /api/listings/deal-analyses-batch. The endpoint
/// replaces the legacy per-listing fan-out on /app/deals so a single page
/// load makes exactly one HTTP call and the backend performs one auth
/// check + one DB roundtrip.
/// </summary>
public class DealAnalysisBatchRequest
{
    public List<int> ListingIds { get; set; } = new();
}

/// <summary>
/// One row of the batch response. <see cref="Analysis"/> is populated only
/// when <see cref="Status"/> is <see cref="DealAnalysisAccessStatus.Allowed"/>.
/// </summary>
public class DealAnalysisBatchItem
{
    public int ListingId { get; set; }
    public DealAnalysisAccessStatus Status { get; set; }
    public DealAnalysisResult? Analysis { get; set; }
}

/// <summary>
/// Response envelope for the deal-analysis batch endpoint.
/// </summary>
public class DealAnalysisBatchResponse
{
    public List<DealAnalysisBatchItem> Items { get; set; } = new();

    /// <summary>
    /// True when the caller's subscription plan grants deal-analysis access.
    /// When false every item is <see cref="DealAnalysisAccessStatus.DeniedTier"/>
    /// and the UI should render an upgrade CTA instead of "no deals".
    /// </summary>
    public bool TierAllowed { get; set; }

    /// <summary>Number of items returned with <c>Allowed</c> status.</summary>
    public int AllowedCount { get; set; }

    /// <summary>Number of items returned with <c>DeniedTier</c> status.</summary>
    public int DeniedTierCount { get; set; }

    /// <summary>Number of items the listing repository did not find.</summary>
    public int NotFoundCount { get; set; }
}
