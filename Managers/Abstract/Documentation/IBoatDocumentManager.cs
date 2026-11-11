using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Boat document CRUD + ownership-aware reads. Narrow slice of the old
/// <c>IDocumentationManager</c> god-interface (T-0688). Matches the
/// methods previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.Documents.cs</c>.
/// </summary>
public interface IBoatDocumentManager
{
    Task<int> UploadBoatDocumentAsync(string userId, int boatId, BoatDocument document);
    Task<bool> ValidateDocumentUploadAsync(string userId, int boatId, BoatDocument document);
    Task<bool> DeleteBoatDocumentAsync(int documentId, string userId);
    Task<List<BoatDocument>> GetBoatDocumentationAsync(int boatId, string? category = null);
    Task<BoatDocument?> GetDocumentDetailsAsync(int documentId, string userId);
    Task<bool> UpdateDocumentMetadataAsync(int documentId, BoatDocument document, string userId);
}
