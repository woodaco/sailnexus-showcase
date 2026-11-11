namespace SailNexus.DTOs.Boats;

/// <summary>
/// Request payload for the AI-powered boat condition analysis endpoint.
/// Accepts optional image URLs and a free-form description; at least one
/// must be provided for a meaningful response.
/// </summary>
public class ConditionAnalysisRequest
{
    public List<string>? ImageUrls { get; set; }
    public string? Description { get; set; }
}

/// <summary>
/// Request payload for the negotiation-strategy recommendation endpoint.
/// <see cref="MarketValue"/> is an optional buyer-supplied valuation used
/// to anchor the strategy when the server cannot derive one from comps.
/// </summary>
public class NegotiationStrategyRequest
{
    public decimal? MarketValue { get; set; }
}

/// <summary>
/// Request payload for the natural-language boat search endpoint.
/// <see cref="Query"/> is the raw user prompt (e.g. "blue water cruiser
/// under 200k in florida").
/// </summary>
public class NaturalLanguageSearchRequest
{
    public string Query { get; set; } = string.Empty;
}

/// <summary>
/// Request payload for the AI-powered side-by-side comparison narrative
/// endpoint. <see cref="BoatIds"/> are the 2–5 listing IDs the buyer has
/// added to their comparison tray.
/// </summary>
public class ComparisonAnalysisRequest
{
    public List<int> BoatIds { get; set; } = new();
}
