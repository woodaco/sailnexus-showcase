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

    public async Task<DocumentVerificationResult> VerifyDocumentAsync(int documentId)
    {
        try
        {
            var document = await _repository.FindDocumentAsync(documentId);
            if (document == null)
            {
                return new DocumentVerificationResult
                {
                    IsVerified = false,
                    Issues = new List<string> { "Document not found" }
                };
            }

            var result = new DocumentVerificationResult
            {
                IsVerified = true,
                VerificationDate = DateTime.UtcNow,
                VerificationSource = "System Verification"
            };

            // Basic verification checks
            if (!FileExistsCheck(document.FilePath))
            {
                result.Issues.Add("Physical file not found");
                result.IsVerified = false;
            }

            if (document.ExpirationDate.HasValue && document.ExpirationDate.Value < DateTime.UtcNow)
            {
                result.Issues.Add("Document has expired");
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error verifying document {DocumentId}", documentId);
            return new DocumentVerificationResult
            {
                IsVerified = false,
                Issues = new List<string> { "Verification failed due to system error" }
            };
        }
    }

    public async Task<bool> UpdateDocumentVerificationAsync(int documentId, DocumentVerificationResult result, string verifiedBy)
    {
        try
        {
            var document = await _repository.FindDocumentAsync(documentId);
            if (document == null) return false;

            var metadata = string.IsNullOrEmpty(document.MetadataJson)
                ? new Dictionary<string, object>()
                : JsonSerializer.Deserialize<Dictionary<string, object>>(document.MetadataJson) ?? new Dictionary<string, object>();

            metadata["Verified"] = result.IsVerified;
            metadata["VerificationDate"] = result.VerificationDate?.ToString("yyyy-MM-dd");
            metadata["VerifiedBy"] = verifiedBy;
            metadata["VerificationNotes"] = result.VerificationNotes ?? "";

            document.MetadataJson = JsonSerializer.Serialize(metadata);
            await _repository.UpdateDocumentAsync(document);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating document verification for document {DocumentId}", documentId);
            return false;
        }
    }

}
