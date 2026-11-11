using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Narrow impl of <see cref="IClusterPersistenceService"/>. T-0688 carve-out
/// from the legacy partial-class <c>SemanticIntelligenceService.Clusters.cs</c>
/// plus <c>GetAllSemanticClustersAsync</c> formerly on the Statistics
/// partial.
/// </summary>
public sealed class ClusterPersistenceService : IClusterPersistenceService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ClusterPersistenceService> _logger;

    public ClusterPersistenceService(SailboatNexusContext context, ILogger<ClusterPersistenceService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<SemanticClusterDto>> GetClustersAsync(int analysisResultId)
    {
        var clusters = await _context.SemanticClusters
            .Include(c => c.Items.OrderByDescending(i => i.SimilarityScore).Take(5))
            .Where(c => c.SemanticAnalysisResultId == analysisResultId)
            .OrderByDescending(c => c.CoherenceScore)
            .ToListAsync();

        return clusters.Select(SemanticDtoMappers.MapToClusterDto).ToList();
    }

    public async Task<SemanticClusterDto?> GetClusterAsync(int clusterId)
    {
        var cluster = await _context.SemanticClusters
            .Include(c => c.Items)
                .ThenInclude(i => i.BoatListing)
            .FirstOrDefaultAsync(c => c.Id == clusterId);

        return cluster == null ? null : SemanticDtoMappers.MapToClusterDto(cluster);
    }

    public async Task<List<SemanticClusterDto>> GetTopClustersAsync(int limit = 10)
    {
        var clusters = await _context.SemanticClusters
            .Include(c => c.Items.OrderByDescending(i => i.SimilarityScore).Take(3))
            .OrderByDescending(c => c.CoherenceScore)
            .ThenByDescending(c => c.Size)
            .Take(limit)
            .ToListAsync();

        return clusters.Select(SemanticDtoMappers.MapToClusterDto).ToList();
    }

    public async Task<List<SemanticClusterDto>> GetAllSemanticClustersAsync()
    {
        var clusters = await _context.SemanticClusters
            .Include(c => c.Items)
            .Include(c => c.SemanticAnalysisResult)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        _logger.LogInformation("Retrieved {Count} semantic clusters from database", clusters.Count);
        return clusters.Select(c => new SemanticClusterDto
        {
            Id = c.Id,
            ClusterId = c.ClusterId,
            Label = c.Label,
            Description = c.Description,
            Size = c.Size,
            CoherenceScore = c.CoherenceScore,
            KeyThemes = !string.IsNullOrEmpty(c.KeyThemes) ? c.KeyThemes.Split(',') : Array.Empty<string>(),
            MarketCategory = c.MarketCategory,
            AveragePriceFrom = c.AveragePriceFrom,
            AveragePriceTo = c.AveragePriceTo,
            CreatedAt = c.CreatedAt
        }).ToList();
    }

    public async Task<List<SemanticClusterItemDto>> GetClusterItemsAsync(int clusterId)
    {
        var items = await _context.SemanticClusterItems
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticClusterId == clusterId)
            .OrderByDescending(i => i.SimilarityScore)
            .ToListAsync();

        return items.Select(SemanticDtoMappers.MapToClusterItemDto).ToList();
    }

    public async Task<SemanticClusterDto> CreateClusterAsync(SemanticCluster cluster)
    {
        _context.SemanticClusters.Add(cluster);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Created semantic cluster {ClusterId} with {Size} items",
            cluster.ClusterId, cluster.Size);

        return SemanticDtoMappers.MapToClusterDto(cluster);
    }

    public async Task<bool> UpdateClusterAsync(int id, SemanticCluster cluster)
    {
        var existing = await _context.SemanticClusters.FindAsync(id);
        if (existing == null) return false;

        existing.Label = cluster.Label;
        existing.Description = cluster.Description;
        existing.KeyThemes = cluster.KeyThemes;
        existing.MarketCategory = cluster.MarketCategory;

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteClusterAsync(int id)
    {
        var cluster = await _context.SemanticClusters.FindAsync(id);
        if (cluster == null) return false;

        _context.SemanticClusters.Remove(cluster);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Deleted semantic cluster {Id}", id);
        return true;
    }
}
