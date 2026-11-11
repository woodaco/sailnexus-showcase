using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Recommendations;

/// <summary>
/// Builds a deterministic, rule-driven SWOT analysis for any boat listing.
/// Every boat — including fixture-sourced listings — gets a real analysis
/// derived from listing fields, market trends, and price history. There is
/// no LLM call in the critical path; rules fire only when their inputs are
/// present so missing data simply omits the rule rather than fabricating.
/// </summary>
public interface ISwotBuilder
{
    Task<SwotAnalysis> BuildAsync(BoatListing boat, CancellationToken ct);
}
