using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Bulk document operations (multi-upload, multi-delete, archive).
/// Narrow slice of the old <c>IDocumentationManager</c> god-interface
/// (T-0688). Matches the Bulk Operations region previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.BulkAndVerification.cs</c>.
/// </summary>
public interface IBulkDocumentManager
{
    Task<bool> BulkUploadDocumentsAsync(string userId, int boatId, List<BoatDocument> documents);
    Task<bool> ValidateBulkDocumentUploadAsync(string userId, int boatId, List<BoatDocument> documents);
    Task<bool> BulkDeleteDocumentsAsync(List<int> documentIds, string userId);
    Task<bool> ArchiveOldDocumentsAsync(DateTime beforeDate);
}
