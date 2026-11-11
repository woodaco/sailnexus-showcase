namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Result of an AI semantic-similarity comparison between two boats, returned by
/// <c>GET /api/recommendations/semantic-similarity/{boatId1}/{boatId2}</c>. Always wrapped
/// in the canonical <c>ApiResponse&lt;T&gt;</c> envelope so the SPA can consume it uniformly.
/// </summary>
public sealed class SemanticSimilarityResponse
{
    /// <summary>Whether the similarity computation itself succeeded.</summary>
    public bool Success { get; init; }

    public int BoatId1 { get; init; }

    public int BoatId2 { get; init; }

    /// <summary>Cosine similarity in the embedding space, normalized to [0, 1].</summary>
    public decimal SimilarityScore { get; init; }

    /// <summary>
    /// Human-readable, score-derived explanation shown to the user (e.g. "These boats are
    /// very similar in style and characteristics."). Never null on a successful response.
    /// </summary>
    public string Interpretation { get; init; } = string.Empty;

    /// <summary>
    /// Maps a normalized similarity score to a plain-language interpretation. Centralized so
    /// the bucketing stays consistent if the endpoint is ever called from more than one place.
    /// </summary>
    public static string BuildInterpretation(decimal score)
    {
        return score switch
        {
            >= 0.85m => "These boats are extremely similar — they share almost all of their key design and use characteristics.",
            >= 0.70m => "These boats are very similar in style and characteristics.",
            >= 0.55m => "These boats are moderately similar, with several overlapping traits.",
            >= 0.40m => "These boats share some characteristics but differ in notable ways.",
            >= 0.25m => "These boats are largely different in style and intended use.",
            _ => "These boats are quite different from one another.",
        };
    }
}
