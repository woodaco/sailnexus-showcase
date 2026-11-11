namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Algorithm choices exposed to admins via the Market Map advanced drawer.
/// Wire values match the Python <c>ClusteringAlgorithm</c> enum so the .NET
/// recluster request can round-trip into Python config without translation.
/// </summary>
public enum ClusteringAlgorithmDto
{
    KMeans,
    DBSCAN,
    Hierarchical,
    SemanticHybrid,
    MarketBased,
}

public static class ClusteringAlgorithmExtensions
{
    /// <summary>
    /// Wire value sent to the Python clustering API. Lowercase snake matches
    /// the Pydantic enum string repr in scraper_service/semantic/_clustering_types.py.
    /// </summary>
    public static string ToWire(this ClusteringAlgorithmDto algo) => algo switch
    {
        ClusteringAlgorithmDto.KMeans => "kmeans",
        ClusteringAlgorithmDto.DBSCAN => "dbscan",
        ClusteringAlgorithmDto.Hierarchical => "hierarchical",
        ClusteringAlgorithmDto.SemanticHybrid => "semantic_hybrid",
        ClusteringAlgorithmDto.MarketBased => "market_based",
        _ => throw new ArgumentOutOfRangeException(nameof(algo), algo, null),
    };
}
