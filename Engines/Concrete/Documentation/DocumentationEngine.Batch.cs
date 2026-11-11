using SailNexus.Models.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.Ownership;
using SailNexus.Models.Safety;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using System.Text.Json;

namespace SailNexus.Engines.Concrete;

public partial class DocumentationEngine
{

    public async Task<bool> BulkUploadDocumentsAsync(string userId, int boatId, List<BoatDocument> documents)
    {
        try
        {
            var internalUserId = await _userService.GetUserIdAsync(userId);
            var entities = documents.Select(doc => new BoatDocumentEntity
            {
                BoatId = boatId,
                UserId = internalUserId,
                Title = doc.Title,
                Description = doc.Description,
                Category = doc.Category,
                FileName = doc.FileName,
                FilePath = doc.FilePath,
                ContentType = doc.ContentType,
                FileSize = doc.FileSize,
                DocumentDate = doc.DocumentDate,
                UploadedAt = DateTime.UtcNow,
                UploadedBy = userId,
                IsPublic = doc.IsPublic,
                MetadataJson = JsonSerializer.Serialize(doc.Metadata),
                TagsJson = JsonSerializer.Serialize(doc.Tags),
                RelatedCost = doc.RelatedCost,
                RelatedVendor = doc.RelatedVendor,
                ExpirationDate = doc.ExpirationDate
            }).ToList();

            await _repository.AddDocumentEntitiesAsync(entities);

            _logger.LogInformation("Bulk uploaded {Count} documents for boat {BoatId}", documents.Count, boatId);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk uploading documents for boat {BoatId}", boatId);
            return false;
        }
    }

    public async Task<bool> BulkDeleteDocumentsAsync(List<int> documentIds, string userId)
    {
        try
        {
            var internalUserId = await _userService.GetUserIdAsync(userId);
            var documents = await _repository.GetDocumentsByIdsAndUserAsync(documentIds, internalUserId);

            foreach (var doc in documents)
            {
                if (FileExistsCheck(doc.FilePath))
                {
                    FileDeleteAction(doc.FilePath);
                }
            }

            await _repository.RemoveDocumentEntitiesAsync(documents);

            _logger.LogInformation("Bulk deleted {Count} documents", documents.Count);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk deleting documents");
            return false;
        }
    }

    public async Task<bool> ArchiveOldDocumentsAsync(DateTime beforeDate)
    {
        try
        {
            var oldDocuments = await _repository.GetDocumentsUploadedBeforeAsync(beforeDate);

            foreach (var doc in oldDocuments)
            {
                var metadata = string.IsNullOrEmpty(doc.MetadataJson)
                    ? new Dictionary<string, object>()
                    : JsonSerializer.Deserialize<Dictionary<string, object>>(doc.MetadataJson) ?? new Dictionary<string, object>();

                metadata["Archived"] = true;
                metadata["ArchivedDate"] = DateTime.UtcNow.ToString("yyyy-MM-dd");
                doc.MetadataJson = JsonSerializer.Serialize(metadata);
            }

            await _repository.SaveChangesAsync();

            _logger.LogInformation("Archived {Count} documents", oldDocuments.Count);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error archiving old documents");
            return false;
        }
    }

}
