namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Read-only lookup of cluster membership for boat listings. Used by the
/// recommendation similarity scorer (Slice 9) to apply a same-cluster bonus
/// without N+1 queries.
/// </summary>
public interface IClusterMembershipRepository
{
    /// <summary>
    /// Resolve each boat id to its active-analysis cluster key + parent
    /// cluster key (for sibling-cluster matching). Missing boats are
    /// omitted from the result.
    /// </summary>
    Task<IReadOnlyDictionary<int, ClusterMembership>> GetClusterKeysForBoatsAsync(
        IEnumerable<int> boatIds,
        CancellationToken cancellationToken = default);
}

public readonly record struct ClusterMembership(string ClusterKey, string? ParentClusterKey);
