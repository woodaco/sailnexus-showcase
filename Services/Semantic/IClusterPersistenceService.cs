using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// CRUD + read surface for <see cref="SemanticCluster"/> persistence —
/// the narrow contract carved from the legacy
/// ISemanticIntelligenceService god-interface during T-0688. The
/// pre-existing <c>SailNexus.Services.Semantic.Sub.IClusterAdminService</c>
/// is a different surface (admin UI / paged DTOs on top of Python ops)
/// and remains intact alongside it.
/// </summary>
public interface IClusterPersistenceService
{
    Task<List<SemanticClusterDto>> GetClustersAsync(int analysisResultId);
    Task<SemanticClusterDto?> GetClusterAsync(int clusterId);
    Task<List<SemanticClusterDto>> GetTopClustersAsync(int limit = 10);
    Task<List<SemanticClusterDto>> GetAllSemanticClustersAsync();
    Task<List<SemanticClusterItemDto>> GetClusterItemsAsync(int clusterId);
    Task<SemanticClusterDto> CreateClusterAsync(SemanticCluster cluster);
    Task<bool> UpdateClusterAsync(int id, SemanticCluster cluster);
    Task<bool> DeleteClusterAsync(int id);
}
