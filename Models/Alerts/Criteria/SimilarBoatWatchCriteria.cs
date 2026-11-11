using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SailNexus.Models.Alerts.Criteria;

/// <summary>
/// Criteria shape for <see cref="AlertSubscriptionKind.SimilarBoatWatch"/>
/// (Pro tier). The matcher delegates to <c>ISemanticSearchClient</c>
/// to find boats above <see cref="SimilarityThreshold"/> of the configured
/// <see cref="Seed"/>.
///
/// Collapses legacy types 20 (SimilarToBoat) and 21 (SimilarToFavorites) into
/// one Kind via the <see cref="SimilarBoatSeed"/> discriminated union.
/// </summary>
public sealed class SimilarBoatWatchCriteria
{
    public SimilarBoatSeed Seed { get; set; } = null!;

    /// <summary>
    /// Minimum cosine similarity (0.0–1.0) for a candidate to match. Defaults
    /// to 0.7 in the UI; the matcher respects any value the user or migration
    /// writes into the JSON.
    /// </summary>
    public decimal SimilarityThreshold { get; set; } = 0.7m;

    /// <summary>
    /// Cap on matches per notification event — prevents a single embedding
    /// query from spamming the user with 100 boats.
    /// </summary>
    public int MaxMatchesPerEvent { get; set; } = 10;

    /// <summary>
    /// Boat IDs to never notify for. Used to suppress the seed boat itself
    /// and any already-dismissed similar matches.
    /// </summary>
    public List<int>? ExcludeBoatIds { get; set; }
}

/// <summary>
/// Discriminated union for <see cref="SimilarBoatWatchCriteria.Seed"/>. Uses
/// System.Text.Json polymorphism with a <c>$type</c> discriminator.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(SingleBoatSeed), "single")]
[JsonDerivedType(typeof(FavoritesSeed), "favorites")]
[JsonDerivedType(typeof(ClusterSeed), "cluster")]
public abstract class SimilarBoatSeed
{
}

public sealed class SingleBoatSeed : SimilarBoatSeed
{
    public int BoatListingId { get; set; }
}

/// <summary>
/// Seed built from ALL of the user's current favorites. Resolved at match time
/// — favoriting a new boat automatically widens the seed.
/// </summary>
public sealed class FavoritesSeed : SimilarBoatSeed
{
}

public sealed class ClusterSeed : SimilarBoatSeed
{
    public int SemanticClusterId { get; set; }
}
