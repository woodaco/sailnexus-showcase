using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for managing semantic clusters
/// </summary>
public class SemanticClusterRepository : GenericRepository<SemanticCluster>, ISemanticClusterRepository
{
    public SemanticClusterRepository(SailboatNexusContext context) : base(context)
    {
    }

    public async Task<List<SemanticCluster>> GetByAnalysisResultAsync(int analysisResultId, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticClusters
            .Include(c => c.SemanticAnalysisResult)
            .Include(c => c.Items)
            .Where(c => c.SemanticAnalysisResultId == analysisResultId)
            .OrderByDescending(c => c.CoherenceScore)
            .ToListAsync(cancellationToken);
    }

    public async Task<SemanticCluster?> GetWithItemsAsync(int clusterId, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticClusters
            .Include(c => c.SemanticAnalysisResult)
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.Id == clusterId, cancellationToken);
    }

    public async Task<List<SemanticCluster>> SearchAsync(
        string? searchTerm = null,
        string? marketCategory = null,
        decimal? minCoherenceScore = null,
        int? minSize = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticClusters
            .Include(c => c.SemanticAnalysisResult)
            .Include(c => c.Items)
            .AsQueryable();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(c => c.Label.Contains(searchTerm) ||
                                   (c.Description != null && c.Description.Contains(searchTerm)) ||
                                   (c.KeyThemes != null && c.KeyThemes.Contains(searchTerm)));
        }

        if (!string.IsNullOrEmpty(marketCategory))
        {
            query = query.Where(c => c.Description == marketCategory);
        }

        if (minCoherenceScore.HasValue)
        {
            query = query.Where(c => c.CoherenceScore >= minCoherenceScore.Value);
        }

        if (minSize.HasValue)
        {
            query = query.Where(c => c.Size >= minSize.Value);
        }

        return await query
            .OrderByDescending(c => c.CoherenceScore)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticCluster>> GetTopClustersAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticClusters
            .Include(c => c.SemanticAnalysisResult)
            .Include(c => c.Items)
            .OrderByDescending(c => c.CoherenceScore)
            .ThenByDescending(c => c.Size)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticCluster>> GetByMarketCategoryAsync(string marketCategory, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticClusters
            .Include(c => c.SemanticAnalysisResult)
            .Include(c => c.Items)
            .Where(c => c.Description == marketCategory)
            .OrderByDescending(c => c.CoherenceScore)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticCluster>> GetByMinCoherenceScoreAsync(decimal minCoherenceScore, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticClusters
            .Include(c => c.SemanticAnalysisResult)
            .Include(c => c.Items)
            .Where(c => c.CoherenceScore >= minCoherenceScore)
            .OrderByDescending(c => c.CoherenceScore)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticCluster>> GetBySizeRangeAsync(int minSize, int maxSize, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticClusters
            .Include(c => c.SemanticAnalysisResult)
            .Include(c => c.Items)
            .Where(c => c.Size >= minSize && c.Size <= maxSize)
            .OrderByDescending(c => c.CoherenceScore)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<string, object>> GetClusterStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var stats = await _context.SemanticClusters
            .GroupBy(c => 1)
            .Select(g => new
            {
                TotalClusters = g.Count(),
                AverageSize = g.Average(c => c.Size),
                AverageCoherenceScore = g.Average(c => c.CoherenceScore),
                LargestCluster = g.Max(c => c.Size),
                SmallestCluster = g.Min(c => c.Size),
                HighestCoherenceScore = g.Max(c => c.CoherenceScore),
                LowestCoherenceScore = g.Min(c => c.CoherenceScore)
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new Dictionary<string, object>
        {
            ["totalClusters"] = stats?.TotalClusters ?? 0,
            ["averageSize"] = stats?.AverageSize ?? 0,
            ["averageCoherenceScore"] = stats?.AverageCoherenceScore ?? 0,
            ["largestCluster"] = stats?.LargestCluster ?? 0,
            ["smallestCluster"] = stats?.SmallestCluster ?? 0,
            ["highestCoherenceScore"] = stats?.HighestCoherenceScore ?? 0,
            ["lowestCoherenceScore"] = stats?.LowestCoherenceScore ?? 0
        };
    }

    public async Task<List<SemanticCluster>> FindSimilarClustersAsync(int clusterId, int limit = 5, CancellationToken cancellationToken = default)
    {
        var cluster = await _context.SemanticClusters.FindAsync(clusterId, cancellationToken);
        if (cluster == null) return new List<SemanticCluster>();

        // Find similar clusters based on market category and coherence score similarity
        return await _context.SemanticClusters
            .Include(c => c.SemanticAnalysisResult)
            .Include(c => c.Items)
            .Where(c => c.Id != clusterId &&
                       c.Description == cluster.MarketCategory &&
                       Math.Abs(c.CoherenceScore - cluster.CoherenceScore) < 0.2m)
            .OrderBy(c => Math.Abs(c.CoherenceScore - cluster.CoherenceScore))
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetClusterDistributionAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SemanticClusters
            .GroupBy(c => c.Description ?? "Uncategorized")
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);
    }

    public async Task<int> DeleteOrphanedClustersAsync(CancellationToken cancellationToken = default)
    {
        var orphanedClusters = await _context.SemanticClusters
            .Where(c => c.SemanticAnalysisResult == null)
            .ToListAsync(cancellationToken);

        _context.SemanticClusters.RemoveRange(orphanedClusters);
        await _context.SaveChangesAsync(cancellationToken);

        return orphanedClusters.Count();
    }
}
