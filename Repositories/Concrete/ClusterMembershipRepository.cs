using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public sealed class ClusterMembershipRepository : IClusterMembershipRepository
{
    private readonly SailboatNexusContext _context;

    public ClusterMembershipRepository(SailboatNexusContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyDictionary<int, ClusterMembership>> GetClusterKeysForBoatsAsync(
        IEnumerable<int> boatIds,
        CancellationToken cancellationToken = default)
    {
        var ids = boatIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<int, ClusterMembership>();
        }

        // IsPrimary=true uniquely identifies the active cluster row per boat
        // (maintained by the active-analysis pointer flip). One indexed
        // lookup per request beats N similarity-score lookups by a wide
        // margin even on small candidate sets.
        var rows = await _context.SemanticClusterItems
            .AsNoTracking()
            .Where(i => i.IsPrimary
                && i.BoatListingId != null
                && ids.Contains(i.BoatListingId.Value)
                && i.SemanticCluster != null)
            .Select(i => new
            {
                BoatId = i.BoatListingId!.Value,
                Key = i.SemanticCluster!.ClusterKey,
                ParentKey = i.SemanticCluster.ParentClusterKey,
            })
            .ToListAsync(cancellationToken);

        var map = new Dictionary<int, ClusterMembership>(rows.Count);
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.Key)) continue;
            map[row.BoatId] = new ClusterMembership(row.Key, row.ParentKey);
        }
        return map;
    }
}
